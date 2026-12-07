/*
 * Renders the Development-only VNPay mock payment page and forwards a player's selected outcome to MockVnPayGateway.
 * The page imitates the signed VNPay redirect experience, while transaction results/IPN delivery remain simulated.
 * A real sandbox uses VNPay's hosted page instead; this controller must stay inaccessible outside Development.
 */
using System.Globalization;
using System.Text.Encodings.Web;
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

    /// <summary>Builds a payment page with every dynamic value HTML-encoded before writing it into the response.</summary>
    /// <param name="pageInfo">Verified display values and expiry state returned by the mock gateway.</param>
    /// <param name="parameters">Signed raw fields carried as hidden form inputs to the completion action.</param>
    /// <returns>An HTML document with mock outcome buttons when the payment has not expired.</returns>
    private string BuildPaymentPage(
        SportManagement.DTOs.Payments.Gateway.MockPaymentPageInfo pageInfo,
        IReadOnlyDictionary<string, string> parameters)
    {
        var encoder = HtmlEncoder.Default;
        var encodedOrderInfo = encoder.Encode(pageInfo.OrderInfo);
        var encodedAmount = encoder.Encode(pageInfo.Amount.ToString("N0", CultureInfo.InvariantCulture));
        var encodedExpiry = encoder.Encode(pageInfo.ExpiresAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture));

        var details =
            "<section class=\"details\"><div class=\"stack\">" +
            "<div class=\"title-row\"><div><span class=\"eyebrow\">VNPAY PAYMENT GATEWAY</span>" +
            "<h1>VNPay Mock Payment</h1></div>" +
            "<span class=\"pill\"><span class=\"dot\" aria-hidden=\"true\"></span>Sandbox Mode</span></div>" +
            "<div class=\"summary\"><div class=\"field\"><span class=\"caption\">Order</span>" +
            $"<span class=\"strong mono break\">{encodedOrderInfo}</span></div>" +
            "<div class=\"split\"><div class=\"field\"><span class=\"caption\">Expires</span>" +
            $"<span class=\"strong mono\">{encodedExpiry}</span></div>" +
            "<div class=\"field\"><span class=\"caption\">Channel</span><span class=\"strong\">VNPay Mock Gateway</span></div></div></div></div>" +
            "<div class=\"amount\"><div><span class=\"eyebrow\">AMOUNT</span>" +
            "<p class=\"caption\">Total payable for pitch booking</p></div>" +
            $"<div class=\"price mono\">{encodedAmount} VND</div></div>" +
            (pageInfo.IsExpired
                ? "<p class=\"expired\"><span class=\"material-symbols-outlined\" aria-hidden=\"true\">timer_off</span>" +
                  $"<span>{encoder.Encode(pageInfo.Message)} Go back to SanDau and start the payment again.</span></p>"
                : "<p class=\"waiting\"><span class=\"spinner\" aria-hidden=\"true\"></span>" +
                  "<span>Waiting for VNPay to confirm the payment. You will be sent back to SanDau automatically.</span></p>") +
            "</section>";

        var devPanel = pageInfo.IsExpired
            ? string.Empty
            : "<aside class=\"dev\" aria-labelledby=\"dev-title\">" +
              "<div class=\"dev-head\"><span class=\"dev-tag\"><span class=\"material-symbols-outlined\" aria-hidden=\"true\">build</span>Developer tool</span>" +
              "<h2 id=\"dev-title\">Simulate VNPay response</h2>" +
              "<p class=\"caption\">Testing only. Customers never see this panel: on the real gateway, VNPay sends the result itself.</p></div>" +
              "<div class=\"dev-body\">" +
              BuildActionForm(parameters, "00", "Success", "check_circle", "success", "Payment succeeded. Redirecting to booking confirmation...") +
              BuildActionForm(parameters, "24", "Cancel", "cancel", "neutral", "User canceled transaction (Code 24). Slot will be released.") +
              BuildActionForm(parameters, "51", "Insufficient funds", "account_balance_wallet", "warning", "Insufficient account balance (Code 51). Payment declined.") +
              BuildActionForm(parameters, "11", "Expire", "timer_off", "danger", "Payment session expired (Code 11). Hold time exceeded.") +
              "</div><div id=\"sim-status\" class=\"status\" aria-live=\"polite\">" +
              "<p id=\"sim-status-text\" class=\"caption\">Pick the result VNPay should return to SanDau.</p></div></aside>";

        return WrapHtml(
            BuildHeader(pageInfo.OrderInfo) +
            $"<main><div class=\"layout\"><div class=\"ticket\">{details}</div>{devPanel}</div></main>" +
            (pageInfo.IsExpired ? string.Empty : StatusScript));
    }

    /// <summary>Builds the sandbox context bar with a link back to the booking in the SanDau frontend.</summary>
    /// <param name="orderInfo">Signed order description, which carries the booking id ("Booking payment {id}").</param>
    /// <returns>Header markup; the back link uses only a parsed GUID and the configured frontend origin.</returns>
    private string BuildHeader(string orderInfo)
    {
        var backUrl = "javascript:history.back()";
        var match = System.Text.RegularExpressions.Regex.Match(orderInfo ?? string.Empty,
            "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        if (match.Success && Guid.TryParse(match.Value, out var bookingId) &&
            Uri.TryCreate(_options.FrontendReturnUrl, UriKind.Absolute, out var frontend) &&
            (frontend.Scheme == Uri.UriSchemeHttp || frontend.Scheme == Uri.UriSchemeHttps))
        {
            backUrl = $"{frontend.GetLeftPart(UriPartial.Authority)}/bookings/{bookingId:D}";
        }

        return "<header class=\"bar\"><div class=\"brand\"><div class=\"logo\" aria-hidden=\"true\">VN</div>" +
               "<span class=\"badge-text\">VNPay Sandbox · Payment Simulator</span></div>" +
               $"<a class=\"back\" href=\"{HtmlEncoder.Default.Encode(backUrl)}\">" +
               "<span class=\"material-symbols-outlined\" aria-hidden=\"true\">arrow_back</span><span>Back to Match Ticket</span></a></header>";
    }

    /// <summary>Builds a form whose dynamic hidden parameter names and values are HTML-encoded.</summary>
    /// <param name="parameters">The original signed vnp_ payment-link values.</param>
    /// <param name="responseCode">The fixed mock outcome code submitted by this button.</param>
    /// <param name="buttonText">The fixed display label for this outcome.</param>
    /// <param name="icon">Fixed Material Symbols icon name.</param>
    /// <param name="tone">Fixed style tone: success, neutral, warning or danger.</param>
    /// <param name="statusMessage">Fixed status line shown while the outcome is submitted.</param>
    /// <returns>An HTML form posting all original values plus the selected response code.</returns>
    private static string BuildActionForm(
        IReadOnlyDictionary<string, string> parameters,
        string responseCode,
        string buttonText,
        string icon,
        string tone,
        string statusMessage)
    {
        var encoder = HtmlEncoder.Default;
        var hiddenInputs = string.Concat(parameters.Select(parameter =>
            $"<input type=\"hidden\" name=\"{encoder.Encode(parameter.Key)}\" value=\"{encoder.Encode(parameter.Value)}\">"));
        var fill = tone == "success" ? " fill" : string.Empty;
        return $"<form method=\"post\" action=\"/mock-vnpay/complete\" data-tone=\"{tone}\" " +
               $"data-message=\"{encoder.Encode(buttonText + ": " + statusMessage)}\">{hiddenInputs}" +
               $"<input type=\"hidden\" name=\"responseCode\" value=\"{encoder.Encode(responseCode)}\">" +
               $"<button type=\"submit\" class=\"btn {tone}\"><span class=\"btn-label\">" +
               $"<span class=\"material-symbols-outlined icon{fill}\" aria-hidden=\"true\">{icon}</span>" +
               $"<span>{encoder.Encode(buttonText)}</span></span>" +
               $"<span class=\"code mono\">{encoder.Encode(responseCode)}</span></button></form>";
    }

    /// <summary>Shows the chosen outcome in the developer panel footer and blocks double submits before the form posts.</summary>
    private const string StatusScript =
        "<script>document.querySelectorAll('form[data-tone]').forEach(function(f){f.addEventListener('submit',function(e){" +
        "if(f.dataset.sent){e.preventDefault();return;}f.dataset.sent='1';" +
        "document.querySelectorAll('.dev button').forEach(function(b){b.disabled=true;});" +
        "var box=document.getElementById('sim-status');box.className='status '+f.dataset.tone;" +
        "var t=document.getElementById('sim-status-text');t.className='caption strong';t.textContent=f.dataset.message;});});</script>";

    /// <summary>Builds an HTML error page after encoding the supplied message.</summary>
    /// <param name="message">The validation or expiry message to display.</param>
    /// <returns>A styled HTML document containing only encoded dynamic text.</returns>
    private static string BuildMessagePage(string message)
    {
        return WrapHtml(
            "<header class=\"bar\"><div class=\"brand\"><div class=\"logo\" aria-hidden=\"true\">VN</div>" +
            "<span class=\"badge-text\">VNPay Sandbox · Payment Simulator</span></div>" +
            "<a class=\"back\" href=\"javascript:history.back()\"><span class=\"material-symbols-outlined\" aria-hidden=\"true\">arrow_back</span><span>Go back</span></a></header>" +
            "<main><div class=\"notice\"><span class=\"material-symbols-outlined\" aria-hidden=\"true\">error</span>" +
            $"<div><span class=\"eyebrow\">VNPAY PAYMENT GATEWAY</span><h1>Payment link rejected</h1><p>{HtmlEncoder.Default.Encode(message)}</p></div></div></main>");
    }

    private const string PageStyles =
        ":root{--primary:#0F1F38;--primary-hover:#1B2F4F;--accent:#EE7AB1;--accent-hover:#F49AC4;--bg:#F3F4F6;--surface:#FFF;--border:#E2E8F0;" +
        "--sec:#475569;--blue:#C7E3FA;--purple-soft:#EEE6FD;--neutral:#E9EBED;--warn:#92400E;--warn-s:#F2E8E2;--danger:#B91C1C;--danger-s:#F7E4E4;" +
        "--success:#166534;--success-s:#E3EDE7;--muted:#64748B}" +
        "*{box-sizing:border-box}html,body{margin:0}" +
        "body{background:var(--bg);color:var(--primary);font-family:Fredoka,'Be Vietnam Pro',sans-serif;font-size:14px;line-height:20px;min-height:100vh;display:flex;flex-direction:column}" +
        "h1,h2,p{margin:0}.mono{font-variant-numeric:tabular-nums}.break{word-break:break-all}" +
        ".material-symbols-outlined{display:inline-block;width:1em;height:1em;line-height:1!important;overflow:hidden;white-space:nowrap;vertical-align:middle;font-size:20px}" +
        ".fill{font-variation-settings:'FILL' 1}" +
        ".bar{background:var(--surface);border-bottom:1px solid var(--border);padding:12px 24px;display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:12px}" +
        ".brand{display:flex;align-items:center;gap:12px}.logo{width:32px;height:32px;border-radius:8px;background:var(--primary);color:#fff;font-weight:600;display:flex;align-items:center;justify-content:center}" +
        ".badge-text{font-size:12px;line-height:16px;font-weight:600}" +
        ".back{display:inline-flex;align-items:center;gap:4px;font-weight:600;color:var(--primary);text-decoration:underline;text-underline-offset:4px;border-radius:8px}" +
        ".back .material-symbols-outlined{font-size:18px}.back:hover{color:var(--primary-hover)}" +
        "a:focus-visible,button:focus-visible{outline:2px solid var(--primary);outline-offset:2px}" +
        "main{flex:1;display:flex;align-items:flex-start;justify-content:center;padding:32px 16px}" +
        ".ticket{position:relative;width:100%;max-width:960px;background:var(--surface);border:2px solid var(--primary);border-radius:12px;box-shadow:4px 4px 0 var(--primary);display:flex;flex-direction:column}" +
        ".details{padding:24px;display:flex;flex-direction:column;justify-content:space-between;gap:24px}@media(min-width:768px){.details{padding:32px}}" +
        ".stack{display:flex;flex-direction:column;gap:24px}.title-row{display:flex;flex-wrap:wrap;align-items:flex-start;justify-content:space-between;gap:12px}" +
        ".eyebrow{font-size:12px;line-height:16px;letter-spacing:2px;font-weight:600;text-transform:uppercase;color:var(--sec)}" +
        "h1{font-size:24px;line-height:32px;font-weight:700;margin-top:4px}@media(min-width:768px){h1{font-size:32px;line-height:40px;letter-spacing:-.25px}}" +
        "h2{font-size:20px;line-height:28px;font-weight:600;margin-top:4px}" +
        ".pill{display:inline-flex;align-items:center;gap:8px;height:28px;padding:0 12px;border-radius:9999px;background:var(--blue);border:1px solid var(--primary);font-size:12px;line-height:16px;font-weight:600}" +
        ".dot{width:8px;height:8px;border-radius:9999px;background:var(--primary)}" +
        ".summary{padding:16px;border:1px solid var(--border);border-radius:12px;background:var(--bg);display:flex;flex-direction:column;gap:16px}" +
        ".field{display:flex;flex-direction:column;gap:4px}.caption{font-size:12px;line-height:16px;color:var(--sec)}.strong{font-weight:600}" +
        ".split{border-top:1px solid var(--border);padding-top:12px;display:grid;grid-template-columns:1fr;gap:16px}@media(min-width:640px){.split{grid-template-columns:1fr 1fr}}" +
        ".amount{padding:16px;border-radius:12px;background:var(--purple-soft);border:2px solid var(--primary);display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:16px}" +
        "@media(min-width:768px){.amount{padding:24px}}.amount .caption{margin-top:4px}" +
        ".price{font-size:28px;line-height:32px;font-weight:700}@media(min-width:768px){.price{font-size:40px;line-height:44px}}" +
        ".layout{width:100%;max-width:1040px;display:flex;flex-direction:column;gap:24px;align-items:stretch}" +
        "@media(min-width:1024px){.layout{flex-direction:row;align-items:flex-start}.layout .ticket{flex:1}}" +
        ".waiting{display:flex;gap:12px;align-items:center;padding:12px 16px;border-radius:12px;background:var(--bg);color:var(--sec)}" +
        ".spinner{width:18px;height:18px;flex:none;border-radius:9999px;border:2px solid var(--border);border-top-color:var(--primary);animation:spin 1s linear infinite}" +
        "@keyframes spin{to{transform:rotate(360deg)}}@media(prefers-reduced-motion:reduce){.spinner{animation:none}}" +
        ".dev{width:100%;background:var(--surface);border:2px dashed var(--warn);border-radius:12px;display:flex;flex-direction:column;overflow:hidden}" +
        "@media(min-width:1024px){.dev{width:340px;flex:none;position:sticky;top:24px}}" +
        ".dev-head{padding:20px 24px;background:var(--warn-s);border-bottom:1px dashed var(--warn)}.dev-head .caption{margin-top:8px}" +
        ".dev-tag{display:inline-flex;align-items:center;gap:6px;height:24px;padding:0 10px;border-radius:9999px;background:var(--warn);color:#fff;font-size:12px;line-height:16px;font-weight:600;letter-spacing:1px;text-transform:uppercase}" +
        ".dev-tag .material-symbols-outlined{font-size:14px}" +
        ".dev-body{padding:20px 24px;display:flex;flex-direction:column;gap:12px}form{margin:0}" +
        ".btn{width:100%;min-height:44px;padding:12px 16px;border-radius:8px;border:2px solid var(--primary);box-shadow:3px 3px 0 var(--primary);background:var(--surface);color:var(--primary);" +
        "display:flex;align-items:center;justify-content:space-between;gap:8px;font:inherit;cursor:pointer;transition:transform 80ms ease-out}" +
        ".btn:hover:not(:disabled){transform:translate(-2px,-2px);background:var(--neutral)}.btn:active:not(:disabled){transform:translate(2px,2px)}" +
        ".btn:disabled{opacity:.6;cursor:progress}.btn.success{min-height:48px;background:var(--accent)}.btn.success:hover:not(:disabled){background:var(--accent-hover)}" +
        ".btn-label{display:flex;align-items:center;gap:8px;font-weight:600}" +
        ".btn.neutral .icon{color:var(--muted)}.btn.warning .icon{color:var(--warn)}.btn.danger .icon{color:var(--danger)}" +
        ".code{padding:4px 8px;border-radius:8px;font-size:12px;line-height:16px;font-weight:600;background:var(--neutral);color:var(--sec)}" +
        ".btn.success .code{background:var(--surface);color:var(--primary)}.btn.warning .code{background:var(--warn-s);color:var(--warn)}.btn.danger .code{background:var(--danger-s);color:var(--danger)}" +
        ".status{padding:16px 24px;border-top:1px solid var(--border);background:var(--bg)}" +
        ".status.success{background:var(--success-s)}.status.success .caption{color:var(--success)}.status.warning{background:var(--warn-s)}.status.warning .caption{color:var(--warn)}" +
        ".status.danger{background:var(--danger-s)}.status.danger .caption{color:var(--danger)}.status.neutral{background:var(--neutral)}" +
        ".expired{display:flex;gap:8px;align-items:flex-start;padding:16px;border-radius:12px;background:var(--danger-s);color:var(--danger);font-weight:600}" +
        ".notice{max-width:560px;width:100%;display:flex;gap:16px;align-items:flex-start;padding:24px;background:var(--surface);border:2px solid var(--primary);border-radius:12px;box-shadow:4px 4px 0 var(--primary)}" +
        ".notice>.material-symbols-outlined{font-size:32px;color:var(--danger)}.notice p{margin-top:8px;color:var(--sec)}";

    /// <summary>Wraps already encoded page content in fixed static HTML markup.</summary>
    /// <param name="body">Static markup plus previously HTML-encoded dynamic values.</param>
    /// <returns>A complete UTF-8-ready HTML document.</returns>
    private static string WrapHtml(string body)
    {
        return "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">" +
               "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
               "<title>VNPay Mock Payment | SanDau</title>" +
               "<link rel=\"preconnect\" href=\"https://fonts.googleapis.com\"><link rel=\"preconnect\" href=\"https://fonts.gstatic.com\" crossorigin>" +
               "<link href=\"https://fonts.googleapis.com/css2?family=Be+Vietnam+Pro:wght@400;500;600;700&amp;family=Fredoka:wght@400;500;600;700&amp;display=swap\" rel=\"stylesheet\">" +
               "<link href=\"https://fonts.googleapis.com/css2?family=Material+Symbols+Outlined:wght,FILL@100..700,0..1&amp;display=block\" rel=\"stylesheet\">" +
               $"<style>{PageStyles}</style></head><body>" +
               body + "</body></html>";
    }
}
