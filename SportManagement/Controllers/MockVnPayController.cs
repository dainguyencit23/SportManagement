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
    /// <returns>A simple HTML document with mock outcome buttons when the payment has not expired.</returns>
    private static string BuildPaymentPage(
        SportManagement.DTOs.Payments.Gateway.MockPaymentPageInfo pageInfo,
        IReadOnlyDictionary<string, string> parameters)
    {
        var encoder = HtmlEncoder.Default;
        var encodedOrderInfo = encoder.Encode(pageInfo.OrderInfo);
        var encodedAmount = encoder.Encode(pageInfo.Amount.ToString("N0", CultureInfo.InvariantCulture));
        var encodedExpiry = encoder.Encode(pageInfo.ExpiresAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture));
        var body = $"<h1>VNPay Mock Payment</h1><p>Order: {encodedOrderInfo}</p><p>Amount: {encodedAmount} VND</p><p>Expires: {encodedExpiry}</p>";

        if (pageInfo.IsExpired)
            return WrapHtml(body + $"<p>{encoder.Encode(pageInfo.Message)}</p>");

        body += "<p>Select a simulated VNPay result:</p>";
        body += BuildActionForm(parameters, "00", "Success");
        body += BuildActionForm(parameters, "24", "Cancel (24)");
        body += BuildActionForm(parameters, "51", "Insufficient funds (51)");
        body += BuildActionForm(parameters, "11", "Expire (11)");
        return WrapHtml(body);
    }

    /// <summary>Builds a form whose dynamic hidden parameter names and values are HTML-encoded.</summary>
    /// <param name="parameters">The original signed vnp_ payment-link values.</param>
    /// <param name="responseCode">The fixed mock outcome code submitted by this button.</param>
    /// <param name="buttonText">The fixed display label for this outcome.</param>
    /// <returns>An HTML form posting all original values plus the selected response code.</returns>
    private static string BuildActionForm(
        IReadOnlyDictionary<string, string> parameters,
        string responseCode,
        string buttonText)
    {
        var encoder = HtmlEncoder.Default;
        var hiddenInputs = string.Concat(parameters.Select(parameter =>
            $"<input type=\"hidden\" name=\"{encoder.Encode(parameter.Key)}\" value=\"{encoder.Encode(parameter.Value)}\">"));
        return $"<form method=\"post\" action=\"/mock-vnpay/complete\">{hiddenInputs}" +
               $"<input type=\"hidden\" name=\"responseCode\" value=\"{encoder.Encode(responseCode)}\">" +
               $"<button type=\"submit\">{encoder.Encode(buttonText)}</button></form>";
    }

    /// <summary>Builds an HTML error page after encoding the supplied message.</summary>
    /// <param name="message">The validation or expiry message to display.</param>
    /// <returns>A minimal HTML document containing only encoded dynamic text.</returns>
    private static string BuildMessagePage(string message)
    {
        return WrapHtml($"<p>{HtmlEncoder.Default.Encode(message)}</p>");
    }

    /// <summary>Wraps already encoded page content in fixed static HTML markup.</summary>
    /// <param name="body">Static markup plus previously HTML-encoded dynamic values.</param>
    /// <returns>A complete UTF-8-ready HTML document.</returns>
    private static string WrapHtml(string body)
    {
        return "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>VNPay Mock</title></head><body>" +
               body + "</body></html>";
    }
}
