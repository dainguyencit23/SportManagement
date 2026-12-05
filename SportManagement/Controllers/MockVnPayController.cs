/*
 * Renders the Development-only VNPay mock payment page and forwards a player's selected outcome to MockVnPayGateway.
 * The page imitates the signed VNPay redirect experience, while transaction results/IPN delivery remain simulated.
 * A real sandbox uses VNPay's hosted page instead; this controller must stay inaccessible outside Development.
 */
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using SportManagement.Services.Implements;

namespace SportManagement.Controllers;

/// <summary>Hosts a local signed VNPay-like payment form for Development only.</summary>
[ApiController]
[Route("mock-vnpay")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class MockVnPayController : ControllerBase
{
    /// <summary>Configuration used to gate the mock page to the Mock provider.</summary>
    private readonly VnPayOptions _options;

    /// <summary>Current ASP.NET Core environment used to prevent mock actions outside Development.</summary>
    private readonly IWebHostEnvironment _environment;

    /// <summary>Mock-specific signing, transaction completion, IPN, and redirect operations.</summary>
    private readonly MockVnPayGateway _gateway;

    // RULE: This unauthenticated mock would let visitors fake payment outcomes if it were exposed outside Development.

    /// <summary>Initializes the hidden mock page with its provider/environment gate and mock adapter.</summary>
    /// <param name="options">Bound payment provider configuration.</param>
    /// <param name="environment">The running application environment.</param>
    /// <param name="gateway">The singleton mock gateway shared with the IPaymentGateway registration.</param>
    public MockVnPayController(
        IOptions<VnPayOptions> options,
        IWebHostEnvironment environment,
        MockVnPayGateway gateway)
    {
        _options = options.Value;
        _environment = environment;
        _gateway = gateway;
    }

    /// <summary>Displays the payment details after verifying the signed URL parameters.</summary>
    /// <returns>Encoded mock payment HTML, or 404 when mock mode is disabled and 400 for invalid/tampered links.</returns>
    [HttpGet("pay")]
    public IActionResult Pay()
    {
        if (!IsMockEnabled())
            return NotFound();
        if (!TryReadParameters(Request.Query, out var parameters))
            return BadRequest("The payment link is missing valid VNPay parameters.");

        var pageInfo = _gateway.GetMockPaymentPageInfo(parameters);
        if (!pageInfo.IsValid)
            return BadRequest(BuildMessagePage(pageInfo.Message));

        return Content(BuildPaymentPage(pageInfo, parameters), "text/html; charset=utf-8");
    }

    /// <summary>Completes the signed payment link with the selected mock result, then redirects to ReturnUrl.</summary>
    /// <param name="responseCode">00 success, 24 customer cancellation, 51 insufficient funds, or 11 expired.</param>
    /// <returns>A redirect to the signed result URL, or 404/400 when the mock is disabled or input is invalid.</returns>
    [HttpPost("complete")]
    public async Task<IActionResult> Complete([FromForm] string responseCode)
    {
        if (!IsMockEnabled())
            return NotFound();
        if (!Request.HasFormContentType || !TryReadParameters(Request.Form, out var parameters))
            return BadRequest("The submitted payment link is missing valid VNPay parameters.");

        try
        {
            var returnUrl = await _gateway.CompleteMockPaymentAsync(parameters, responseCode);
            return Redirect(returnUrl);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(BuildMessagePage(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(BuildMessagePage(exception.Message));
        }
    }

    /// <summary>Checks both environment and configured provider before serving any mock operation.</summary>
    /// <returns>True only for Development with Provider=Mock.</returns>
    private bool IsMockEnabled()
    {
        return _environment.IsDevelopment() &&
               string.Equals(_options.Provider, "Mock", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Copies single-valued vnp_ keys from a query or form collection without normalizing their names.</summary>
    /// <param name="source">The raw query or form key/value collection.</param>
    /// <param name="parameters">Receives all single-valued vnp_ parameters, including the secure hash.</param>
    /// <returns>True when at least one vnp_ key exists and none are repeated.</returns>
    private static bool TryReadParameters(
        IEnumerable<KeyValuePair<string, StringValues>> source,
        out Dictionary<string, string> parameters)
    {
        parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, values) in source)
        {
            if (!key.StartsWith("vnp_", StringComparison.Ordinal))
                continue;
            if (values.Count != 1)
                return false;
            parameters.Add(key, values[0] ?? string.Empty);
        }

        return parameters.Count > 0;
    }

    /// <summary>Fixed GMT+7 offset VNPay uses for the times shown to the player.</summary>
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    /// <summary>Finds the booking id inside the "Booking payment {id}" order description.</summary>
    private static readonly Regex BookingIdPattern = new(
        "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}",
        RegexOptions.CultureInvariant);

    /// <summary>Failure outcomes offered by the sandbox, as (VNPay code, title, explanation).</summary>
    private static readonly (string Code, string Title, string Hint)[] FailureOutcomes =
    {
        ("24", "Customer cancelled", "the player closed the payment"),
        ("51", "Insufficient funds", "the account balance is too low"),
        ("11", "Payment timed out", "the payment window expired")
    };

    /// <summary>Builds the "Payment sandbox" page from the Stitch design, HTML-encoding every dynamic value.</summary>
    /// <param name="pageInfo">Verified display values and expiry state returned by the mock gateway.</param>
    /// <param name="parameters">Signed raw fields carried as hidden form inputs to the completion action.</param>
    /// <returns>The ticket card plus outcome buttons; buttons are disabled when the payment has expired.</returns>
    /// <remarks>
    /// A small script counts down to the expiry, switches the page to the expired state at 00:00, and shows the
    /// "Redirecting" state after an outcome is chosen. The server still rejects expired completions on its own.
    /// </remarks>
    private static string BuildPaymentPage(
        SportManagement.DTOs.Payments.Gateway.MockPaymentPageInfo pageInfo,
        IReadOnlyDictionary<string, string> parameters)
    {
        var encoder = HtmlEncoder.Default;
        var expiresUtc = DateTime.SpecifyKind(pageInfo.ExpiresAtUtc, DateTimeKind.Utc);
        var remaining = expiresUtc - DateTime.UtcNow;
        if (remaining < TimeSpan.Zero || pageInfo.IsExpired)
            remaining = TimeSpan.Zero;
        var countdown = $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";
        var expiresLocal = new DateTimeOffset(expiresUtc).ToOffset(VietnamOffset)
            .ToString("HH:mm · dd/MM/yyyy", CultureInfo.InvariantCulture) + " (GMT+7)";
        var expiresUnixMs = new DateTimeOffset(expiresUtc).ToUnixTimeMilliseconds();

        var bookingMatch = BookingIdPattern.Match(pageInfo.OrderInfo ?? string.Empty);
        var reference = bookingMatch.Success
            ? "#SM-" + bookingMatch.Value.Replace("-", string.Empty)[..8].ToUpperInvariant()
            : "Payment";
        var detail = bookingMatch.Success ? bookingMatch.Value.ToLowerInvariant() : pageInfo.OrderInfo ?? string.Empty;
        var disabled = pageInfo.IsExpired ? " disabled" : string.Empty;

        var hiddenInputs = string.Concat(parameters.Select(parameter =>
            $"<input type=\"hidden\" name=\"{encoder.Encode(parameter.Key)}\" value=\"{encoder.Encode(parameter.Value)}\">"));

        var failures = string.Concat(FailureOutcomes.Select(outcome =>
            $"<form method=\"post\" action=\"/mock-vnpay/complete\">{hiddenInputs}" +
            $"<input type=\"hidden\" name=\"responseCode\" value=\"{outcome.Code}\">" +
            $"<button type=\"submit\" class=\"outcome\"{disabled}><span class=\"code\">{outcome.Code}</span>" +
            $"<span class=\"outcome-text\"><span class=\"outcome-title\">{outcome.Title}</span>" +
            $"<span class=\"outcome-hint\">{outcome.Hint}</span></span>" +
            "<span class=\"icon chevron\" aria-hidden=\"true\">chevron_right</span></button></form>"));

        var body =
            "<section id=\"redirecting\" class=\"banner banner-info\" aria-live=\"polite\" hidden>" +
            "<span class=\"spinner\" aria-hidden=\"true\"></span><span>Redirecting back to SportManagement…</span></section>" +
            $"<section id=\"expired\" class=\"banner banner-error\" role=\"alert\"{(pageInfo.IsExpired ? string.Empty : " hidden")}>" +
            "<span class=\"icon\" aria-hidden=\"true\">timer_off</span><span>This payment has expired. Return to the app to create a new one.</span></section>" +
            "<article class=\"ticket\"><div class=\"ticket-top\"><div class=\"row\">" +
            $"<span class=\"label-lg\">Booking <span class=\"mono\">{encoder.Encode(reference)}</span></span>" +
            "<span class=\"state\"><span id=\"state-dot\" class=\"dot\"></span>" +
            $"<span id=\"state-text\">{(pageInfo.IsExpired ? "Expired" : "Awaiting test action")}</span></span></div>" +
            $"<p class=\"booking-id\">{encoder.Encode(detail)}</p></div>" +
            "<div class=\"tear\" aria-hidden=\"true\"><span class=\"notch notch-left\"></span><span class=\"tear-line\"></span><span class=\"notch notch-right\"></span></div>" +
            "<div class=\"ticket-bottom\"><div class=\"row baseline\"><span class=\"caps\">Amount</span>" +
            $"<span id=\"amount\" class=\"amount\">{encoder.Encode(pageInfo.Amount.ToString("N0", CultureInfo.InvariantCulture))} ₫</span></div>" +
            "<div class=\"row expiry\"><span id=\"expiry\" class=\"expiry-left\"><span class=\"icon\" aria-hidden=\"true\">schedule</span>" +
            $"<span class=\"muted\">Expires in</span><span id=\"countdown\" class=\"mono\">{countdown}</span></span>" +
            $"<span class=\"muted\">{encoder.Encode(expiresLocal)}</span></div></div></article>" +
            $"<form method=\"post\" action=\"/mock-vnpay/complete\">{hiddenInputs}" +
            "<input type=\"hidden\" name=\"responseCode\" value=\"00\">" +
            $"<button type=\"submit\" class=\"primary\"{disabled}><span class=\"icon\" aria-hidden=\"true\">check_circle</span>" +
            "<span>Simulate successful payment</span></button></form>" +
            "<section class=\"failures\" aria-labelledby=\"failure-heading\">" +
            $"<h2 id=\"failure-heading\">Simulate a failure</h2>{failures}</section>";

        var script =
            "<script>(function(){" +
            $"var expiresAt={expiresUnixMs};" +
            "var page=document.body,countdown=document.getElementById('countdown');" +
            "function buttons(){return document.querySelectorAll('button[type=submit]');}" +
            "function setState(text,cls){document.getElementById('state-text').textContent=text;page.className=cls;}" +
            "function expire(){countdown.textContent='00:00';setState('Expired','is-expired');" +
            "document.getElementById('expired').hidden=false;buttons().forEach(function(b){b.disabled=true;});}" +
            "function tick(){if(page.className==='is-redirecting')return;var left=Math.max(0,expiresAt-Date.now());" +
            "if(left<=0){expire();return;}var s=Math.floor(left/1000);" +
            "countdown.textContent=String(Math.floor(s/60)).padStart(2,'0')+':'+String(s%60).padStart(2,'0');" +
            "setTimeout(tick,1000);}" +
            "if(page.className!=='is-expired')tick();" +
            "document.querySelectorAll('form').forEach(function(f){f.addEventListener('submit',function(e){" +
            "if(page.className!==''){e.preventDefault();return;}" +
            "setState('Processing','is-redirecting');document.getElementById('redirecting').hidden=false;" +
            "setTimeout(function(){buttons().forEach(function(b){b.disabled=true;});},0);});});" +
            "})();</script>";

        return WrapHtml(body, pageInfo.IsExpired ? "is-expired" : string.Empty, script);
    }

    /// <summary>Builds the sandbox page with only an error banner, after encoding the supplied message.</summary>
    /// <param name="message">The validation or expiry message to display.</param>
    /// <returns>A complete HTML document containing only encoded dynamic text.</returns>
    private static string BuildMessagePage(string message)
    {
        var body = "<section class=\"banner banner-error\" role=\"alert\"><span class=\"icon\" aria-hidden=\"true\">error</span>" +
                   $"<span>{HtmlEncoder.Default.Encode(message)}</span></section>" +
                   "<p class=\"muted center\">Return to the app and start the payment again.</p>";
        return WrapHtml(body, string.Empty, string.Empty);
    }

    /// <summary>Wraps already encoded page content in the sandbox shell: header strip, 480px column and footer note.</summary>
    /// <param name="body">Static markup plus previously HTML-encoded dynamic values.</param>
    /// <param name="bodyClass">Fixed state class: empty, "is-expired" or "is-redirecting".</param>
    /// <param name="script">Fixed inline script, or empty.</param>
    /// <returns>A complete UTF-8-ready HTML document.</returns>
    private static string WrapHtml(string body, string bodyClass, string script)
    {
        return "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">" +
               "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
               "<title>Payment Sandbox – Simulated VNPay</title>" +
               "<link rel=\"stylesheet\" href=\"https://fonts.googleapis.com/css2?family=Barlow+Condensed:wght@700&family=Be+Vietnam+Pro:wght@400;600&family=JetBrains+Mono:wght@700&display=swap\">" +
               "<link rel=\"stylesheet\" href=\"https://fonts.googleapis.com/css2?family=Material+Symbols+Outlined:opsz,wght,FILL,GRAD@20..48,300,0..1,0&display=block\">" +
               $"<style>{PageCss}</style></head><body class=\"{bodyClass}\">" +
               "<header class=\"strip\"><div class=\"column strip-inner\"><span class=\"strip-title\">Payment sandbox</span>" +
               "<span class=\"pill\">TEST MODE · Simulated VNPay</span></div></header>" +
               $"<main class=\"column\">{body}" +
               "<footer class=\"note\">No real money is charged. This page only exists in the test environment.</footer></main>" +
               script + "</body></html>";
    }

    /// <summary>Styles from the Stitch "payment_sandbox" screens (colours, type scale and spacing tokens).</summary>
    private const string PageCss =
        "*{box-sizing:border-box}" +
        "body{margin:0;min-height:100vh;background:#F3F1EA;color:#15181D;font:400 14px/20px 'Be Vietnam Pro',system-ui,sans-serif;-webkit-font-smoothing:antialiased}" +
        ".column{width:100%;max-width:480px;margin:0 auto;padding-left:16px;padding-right:16px}" +
        ".strip{background:#15181D;color:#fff;border-bottom:1px solid #DFDDD5}" +
        ".strip-inner{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;padding-top:12px;padding-bottom:12px}" +
        ".strip-title{font:700 18px/24px 'Barlow Condensed',sans-serif;letter-spacing:.06em;text-transform:uppercase}" +
        ".pill{padding:2px 10px;border-radius:9999px;background:#D6FF3D;color:#15181D;font:600 11px/14px 'Be Vietnam Pro',sans-serif}" +
        "main{display:flex;flex-direction:column;gap:16px;padding-top:24px;padding-bottom:24px}" +
        "form{margin:0}" +
        ".icon{font-family:'Material Symbols Outlined';font-weight:normal;font-style:normal;font-size:18px;line-height:1;display:inline-block;width:1em;height:1em;overflow:hidden;white-space:nowrap;flex-shrink:0;font-variation-settings:'wght' 300}" +
        ".banner{display:flex;align-items:center;gap:12px;padding:16px;border-radius:6px;font-weight:600}" +
        ".banner[hidden]{display:none}" +
        ".banner-info{background:#E3F1EA;border:1px solid #0D5C3A;color:#093E27}" +
        ".banner-error{background:#FEE2E2;border:1px solid #BA1A1A;color:#991B1B;align-items:flex-start}" +
        ".banner-error .icon{font-size:20px}" +
        ".spinner{width:20px;height:20px;border-radius:50%;border:2px solid #0D5C3A;border-top-color:transparent;animation:spin 1s linear infinite;flex-shrink:0}" +
        "@keyframes spin{to{transform:rotate(360deg)}}" +
        ".ticket{background:#fff;border:1px solid #DFDDD5;border-radius:6px;overflow:hidden}" +
        ".ticket-top{padding:16px;display:flex;flex-direction:column;gap:4px}" +
        ".row{display:flex;align-items:center;justify-content:space-between;gap:8px}" +
        ".baseline{align-items:baseline;gap:12px}" +
        ".label-lg{font-weight:600;white-space:nowrap}" +
        ".mono{font:700 16px/22px 'JetBrains Mono',monospace;font-variant-numeric:tabular-nums}" +
        ".state{display:inline-flex;align-items:center;gap:6px;text-align:right;font-size:11px;line-height:14px;font-weight:600;color:#5B5E60}" +
        ".dot{width:8px;height:8px;border-radius:50%;background:#0D5C3A}" +
        ".booking-id{margin:0;font:400 12px/16px 'JetBrains Mono',monospace;color:#5B5E60;word-break:break-all}" +
        ".tear{display:flex;align-items:center;padding:8px 16px}" +
        ".notch{width:16px;height:16px;border-radius:50%;background:#F3F1EA;border:1px solid #DFDDD5;flex-shrink:0}" +
        ".notch-left{margin-left:-24px}.notch-right{margin-right:-24px}" +
        ".tear-line{flex:1;border-top:2px dashed #DFDDD5;margin:0 8px}" +
        ".ticket-bottom{padding:16px;background:#EAE7DD;display:flex;flex-direction:column;gap:12px}" +
        ".caps{font-size:11px;line-height:14px;font-weight:600;text-transform:uppercase;letter-spacing:.08em;color:#5B5E60}" +
        ".amount{font:700 32px/36px 'Barlow Condensed',sans-serif;letter-spacing:-.25px;color:#0D5C3A;font-variant-numeric:tabular-nums}" +
        ".expiry{padding-top:8px;border-top:1px solid #DFDDD5;flex-wrap:wrap}" +
        ".expiry-left{display:flex;align-items:center;gap:6px}.expiry-left .icon{color:#0D5C3A}" +
        ".muted{font-size:12px;line-height:16px;color:#5B5E60;font-variant-numeric:tabular-nums}" +
        ".center{text-align:center;margin:0}" +
        "button{font:inherit;cursor:pointer}button:disabled{cursor:not-allowed}" +
        ".primary{width:100%;display:inline-flex;align-items:center;justify-content:center;gap:8px;padding:12px 16px;border-radius:6px;border:1px solid #0D5C3A;background:#0D5C3A;color:#fff;font-weight:600;transition:opacity 120ms ease-out}" +
        ".primary:hover:not(:disabled){opacity:.95}" +
        ".primary:disabled{background:#E0DDD1;border-color:#DFDDD5;color:#5B5E60}" +
        ".failures{display:flex;flex-direction:column;gap:8px}" +
        ".failures h2{margin:0;font:700 18px/24px 'Barlow Condensed',sans-serif;letter-spacing:.06em;text-transform:uppercase}" +
        ".outcome{width:100%;text-align:left;display:flex;align-items:center;gap:12px;padding:12px;border-radius:6px;border:1px solid #DFDDD5;background:#fff;color:#15181D;transition:background 120ms ease-out}" +
        ".outcome:hover:not(:disabled){background:#EAE7DD}" +
        ".outcome:disabled{background:#EAE7DD;color:#5B5E60}" +
        ".code{padding:2px 8px;border-radius:4px;background:#EAE7DD;border:1px solid #DFDDD5;font:600 12px/16px 'JetBrains Mono',monospace;align-self:flex-start;flex-shrink:0}" +
        ".outcome:disabled .code{background:#fff}" +
        ".outcome-text{flex:1;min-width:0;display:flex;flex-direction:column}" +
        ".outcome-title{font-weight:600}" +
        ".outcome-hint{font-size:12px;line-height:16px;color:#5B5E60}" +
        ".chevron{color:#5B5E60}" +
        ".note{padding-top:8px;border-top:1px solid #DFDDD5;text-align:center;font-size:12px;line-height:16px;color:#5B5E60}" +
        ".is-expired .failures h2,.is-redirecting .failures h2{color:#5B5E60}" +
        ".is-expired .dot{background:#BA1A1A}.is-expired .state{color:#15181D}" +
        ".is-expired .amount{color:#5B5E60}" +
        ".is-expired .expiry-left,.is-expired .expiry-left .icon,.is-expired .expiry-left .muted{color:#BA1A1A}" +
        ".is-redirecting .expiry-left .icon{color:#5B5E60}";
}
