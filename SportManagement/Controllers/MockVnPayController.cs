using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using SportManagement.DTOs.Payments.Gateway;
using SportManagement.Services.Implements;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/mock-vnpay")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed partial class MockVnPayController : ControllerBase
{
    private readonly VnPayOptions _options;
    private readonly IWebHostEnvironment _environment;
    private readonly MockVnPayGateway _gateway;

    public MockVnPayController(
        IOptions<VnPayOptions> options,
        IWebHostEnvironment environment,
        MockVnPayGateway gateway)
    {
        _options = options.Value;
        _environment = environment;
        _gateway = gateway;
    }

    [HttpGet("pay")]
    public ActionResult<MockPaymentPageResponse> Pay()
    {
        if (!IsMockEnabled())
            return NotFound();
        if (!TryReadParameters(Request.Query, out var parameters))
            return Problem("The payment link is missing valid VNPay parameters.", statusCode: StatusCodes.Status400BadRequest);

        var pageInfo = _gateway.GetMockPaymentPageInfo(parameters);
        if (!pageInfo.IsValid)
            return Problem(pageInfo.Message, statusCode: StatusCodes.Status400BadRequest);

        var bookingMatch = GuidPattern().Match(pageInfo.OrderInfo);
        return Ok(new MockPaymentPageResponse
        {
            OrderInfo = pageInfo.OrderInfo,
            Amount = pageInfo.Amount,
            ExpiresAtUtc = pageInfo.ExpiresAtUtc,
            IsExpired = pageInfo.IsExpired,
            Message = pageInfo.Message,
            BookingId = bookingMatch.Success && Guid.TryParse(bookingMatch.Value, out var bookingId) ? bookingId : null
        });
    }

    [HttpPost("complete")]
    public async Task<ActionResult<MockPaymentCompleteResponse>> Complete([FromBody] MockPaymentCompleteRequest request)
    {
        if (!IsMockEnabled())
            return NotFound();

        var parameters = request.Parameters
            .Where(parameter => parameter.Key.StartsWith("vnp_", StringComparison.Ordinal))
            .ToDictionary(parameter => parameter.Key, parameter => parameter.Value ?? string.Empty, StringComparer.Ordinal);
        if (parameters.Count == 0)
            return Problem("The submitted payment link is missing valid VNPay parameters.", statusCode: StatusCodes.Status400BadRequest);

        try
        {
            var returnUrl = await _gateway.CompleteMockPaymentAsync(parameters, request.ResponseCode);
            return Ok(new MockPaymentCompleteResponse { ReturnUrl = returnUrl });
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return Problem(exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private bool IsMockEnabled()
    {
        return _environment.IsDevelopment() &&
               string.Equals(_options.Provider, "Mock", StringComparison.OrdinalIgnoreCase);
    }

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

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidPattern();
}
