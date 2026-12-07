using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using SportManagement.Services.Implements;

namespace SportManagement.Controllers;

[ApiController]
[Route("mock-vnpay")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class MockVnPayController : ControllerBase
{
    private readonly VnPayOptions _options;
    private readonly IWebHostEnvironment _environment;
    private readonly MockVnPayGateway _gateway;

    public MockVnPayController(IOptions<VnPayOptions> options, IWebHostEnvironment environment, MockVnPayGateway gateway)
    {
        _options = options.Value;
        _environment = environment;
        _gateway = gateway;
    }

    [HttpGet("pay")]
    public IActionResult Pay()
    {
        if (!IsMockEnabled())
            return NotFound();
        if (!TryReadParameters(Request.Query, out var parameters))
            return BadRequest("The payment link is missing valid VNPay parameters");
        var pageInfo = _gateway.GetMockPaymentPageInfo(parameters);
        if (!pageInfo.IsValid)
            return BadRequest(BuildMessagePage(pageInfo.Message));
        return Content(BuildPaymentPage(pageInfo, parameters), "text/html; charset=utf-8");
    }

    [HttpPost("complete")]
    public async Task<IActionResult> Complete([FromForm] string responseCode)
    {
        if (!IsMockEnabled())
            return NotFound();
        if (!Request.HasFormContentType || !TryReadParameters(Request.Form, out var parameters))
            return BadRequest("The submitted payment link is missing valid VNPay parameters");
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

    private bool IsMockEnabled()
    {
        return _environment.IsDevelopment() && string.Equals(_options.Provider, "Mock", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryReadParameters(IEnumerable<KeyValuePair<string, StringValues>> source, out Dictionary<string, string> parameters)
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

    private static string BuildPaymentPage(SportManagement.DTOs.Payments.Gateway.MockPaymentPageInfo pageInfo, IReadOnlyDictionary<string, string> parameters)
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

    private static string BuildActionForm(IReadOnlyDictionary<string, string> parameters, string responseCode, string buttonText)
    {
        var encoder = HtmlEncoder.Default;
        var hiddenInputs = string.Concat(parameters.Select(parameter => $"<input type=\"hidden\" name=\"{encoder.Encode(parameter.Key)}\" value=\"{encoder.Encode(parameter.Value)}\">"));
        return $"<form method=\"post\" action=\"/mock-vnpay/complete\">{hiddenInputs}" + $"<input type=\"hidden\" name=\"responseCode\" value=\"{encoder.Encode(responseCode)}\">" + $"<button type=\"submit\">{encoder.Encode(buttonText)}</button></form>";
    }

    private static string BuildMessagePage(string message)
    {
        return WrapHtml($"<p>{HtmlEncoder.Default.Encode(message)}</p>");
    }

    private static string WrapHtml(string body)
    {
        return "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>VNPay Mock</title></head><body>" + body + "</body></html>";
    }
}
