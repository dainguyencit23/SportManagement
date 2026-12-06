using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using SportManagement.DTOs.Payments.Gateway;
using SportManagement.DTOs.Payments.Responses;
using SportManagement.Services.Exceptions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

/// <summary>Processes VNPay IPN callbacks and displays verified browser return results.</summary>
[ApiController]
[Route("api/payments/vnpay")]
public sealed class VnPayCallbackController : ControllerBase
{
    private const string RetryableIpnMessage = "Unknown error";
    private const string ReturnStatusMessage = "Final payment status is confirmed asynchronously via IPN.";
    private readonly IPaymentService _paymentService;
    private readonly IRecoveryOptionService _recoveryOptionService;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<VnPayCallbackController> _logger;

    /// <summary>Initializes the VNPay callback endpoints with payment services and environment logging.</summary>
    /// <param name="paymentService">The service that applies signed IPN callbacks.</param>
    /// <param name="paymentGateway">The gateway used to verify display-only return data.</param>
    /// <param name="environment">The current hosting environment.</param>
    /// <param name="logger">The callback controller logger.</param>
    public VnPayCallbackController(
        IPaymentService paymentService,
        IRecoveryOptionService recoveryOptionService,
        IPaymentGateway paymentGateway,
        IWebHostEnvironment environment,
        ILogger<VnPayCallbackController> logger)
    {
        _paymentService = paymentService;
        _recoveryOptionService = recoveryOptionService;
        _paymentGateway = paymentGateway;
        _environment = environment;
        _logger = logger;
    }

    /// <summary>Accepts a VNPay IPN and returns the protocol acknowledgement as JSON.</summary>
    /// <returns>A VNPay response code and safe message with HTTP 200.</returns>
    [HttpGet("ipn")]
    [AllowAnonymous]
    public async Task<IActionResult> Ipn()
    {
        Response.Headers["Cache-Control"] = "no-store";
        string? merchantReference = null;

        try
        {
            var hasUniqueParameters = TryReadQueryParameters(out var parameters);
            parameters.TryGetValue("vnp_TxnRef", out merchantReference);
            if (!hasUniqueParameters)
            {
                LogIpnOutcome(merchantReference, PaymentCallbackOutcome.InvalidSignature);
                return Ok(CreateIpnResponse("97", "Invalid signature"));
            }

            var result = await _paymentService.HandleGatewayCallbackAsync(parameters);
            if (result.PaymentId.HasValue
                && result.Outcome is PaymentCallbackOutcome.Processed or PaymentCallbackOutcome.AlreadyProcessed
                && !await _recoveryOptionService.HandlePaymentResultAsync(result.PaymentId.Value))
            {
                _logger.LogError(
                    "Recovery completion for payment {PaymentId} is unresolved and must be retried.",
                    result.PaymentId.Value);
                return Ok(CreateIpnResponse("99", RetryableIpnMessage));
            }
            LogIpnOutcome(merchantReference, result.Outcome);
            return Ok(MapIpnResponse(result.Outcome));
        }
        catch (ConcurrencyConflictException)
        {
            _logger.LogWarning(
                "VNPay IPN for merchant reference {MerchantReference} ended with outcome {Outcome}.",
                merchantReference,
                "ConcurrencyConflict");
            return Ok(CreateIpnResponse("99", RetryableIpnMessage));
        }
        catch (Exception)
        {
            _logger.LogError(
                "VNPay IPN for merchant reference {MerchantReference} ended with outcome {Outcome}.",
                merchantReference,
                PaymentCallbackOutcome.Error);
            return Ok(CreateIpnResponse("99", RetryableIpnMessage));
        }
    }

    /// <summary>Verifies and displays the browser return without changing payment state.</summary>
    /// <returns>A JSON result with verified details only when the callback signature is valid.</returns>
    [HttpGet("return")]
    [AllowAnonymous]
    public async Task<IActionResult> Return()
    {
        Response.Headers["Cache-Control"] = "no-store";
        string? merchantReference = null;

        try
        {
            var hasUniqueParameters = TryReadQueryParameters(out var parameters);
            parameters.TryGetValue("vnp_TxnRef", out merchantReference);
            if (!hasUniqueParameters)
                return Ok(CreateUnverifiedReturnResponse("Payment result could not be verified."));

            GatewayCallbackResult callback;
            try
            {
                callback = await _paymentGateway.VerifyCallbackAsync(parameters);
            }
            catch (InvalidOperationException) when (!_environment.IsDevelopment())
            {
                _logger.LogWarning(
                    "VNPay return verification for merchant reference {MerchantReference} ended with outcome {Outcome}.",
                    merchantReference,
                    "Unavailable");
                return Ok(CreateUnverifiedReturnResponse("Payment result is unavailable"));
            }
            catch (Exception)
            {
                _logger.LogError(
                    "VNPay return verification for merchant reference {MerchantReference} ended with outcome {Outcome}.",
                    merchantReference,
                    "Error");
                return Ok(CreateUnverifiedReturnResponse("Payment result could not be verified."));
            }

            if (!callback.IsSignatureValid)
                return Ok(CreateUnverifiedReturnResponse("Payment result could not be verified."));

            Guid? paymentId = Guid.TryParseExact(callback.MerchantReference, "N", out var parsedPaymentId)
                ? parsedPaymentId
                : null;
            var transactionSucceeded = !parameters.TryGetValue("vnp_TransactionStatus", out var transactionStatus)
                || transactionStatus == "00";

            return Ok(new VnPayReturnResponseDto
            {
                Success = callback.ResponseCode == "00" && transactionSucceeded,
                PaymentId = paymentId,
                ResponseCode = callback.ResponseCode,
                Message = ReturnStatusMessage
            });
        }
        catch (Exception)
        {
            _logger.LogError(
                "VNPay return processing for merchant reference {MerchantReference} ended with outcome {Outcome}.",
                merchantReference,
                "Error");
            return Ok(CreateUnverifiedReturnResponse("Payment result could not be verified."));
        }
    }

    private bool TryReadQueryParameters(out Dictionary<string, string> parameters)
    {
        parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        var rawQuery = Request.QueryString.Value;
        if (string.IsNullOrEmpty(rawQuery))
            return true;

        if (rawQuery[0] == '?')
            rawQuery = rawQuery[1..];
        if (rawQuery.Length == 0)
            return true;

        // RULE: duplicate keys are rejected to prevent parameter pollution.
        foreach (var segment in rawQuery.Split('&', StringSplitOptions.None))
        {
            var separatorIndex = segment.IndexOf('=');
            var rawKey = separatorIndex >= 0 ? segment[..separatorIndex] : segment;
            var rawValue = separatorIndex >= 0 ? segment[(separatorIndex + 1)..] : string.Empty;
            var key = WebUtility.UrlDecode(rawKey) ?? string.Empty;
            var value = WebUtility.UrlDecode(rawValue) ?? string.Empty;
            if (!parameters.TryAdd(key, value))
                return false;
        }

        return true;
    }

    private void LogIpnOutcome(string? merchantReference, PaymentCallbackOutcome outcome)
    {
        switch (outcome)
        {
            case PaymentCallbackOutcome.Processed:
            case PaymentCallbackOutcome.AlreadyProcessed:
                _logger.LogInformation(
                    "VNPay IPN for merchant reference {MerchantReference} ended with outcome {Outcome}.",
                    merchantReference,
                    outcome);
                break;
            case PaymentCallbackOutcome.InvalidSignature:
            case PaymentCallbackOutcome.OrderNotFoundOrInvalidMerchantReference:
            case PaymentCallbackOutcome.AmountMismatch:
                _logger.LogWarning(
                    "VNPay IPN for merchant reference {MerchantReference} ended with outcome {Outcome}.",
                    merchantReference,
                    outcome);
                break;
            default:
                _logger.LogError(
                    "VNPay IPN for merchant reference {MerchantReference} ended with outcome {Outcome}.",
                    merchantReference,
                    outcome);
                break;
        }
    }

    private static VnPayIpnResponseDto MapIpnResponse(PaymentCallbackOutcome outcome)
    {
        return outcome switch
        {
            PaymentCallbackOutcome.Processed => CreateIpnResponse("00", "Confirm Success"),
            PaymentCallbackOutcome.AlreadyProcessed => CreateIpnResponse("02", "Order already confirmed"),
            PaymentCallbackOutcome.InvalidSignature => CreateIpnResponse("97", "Invalid signature"),
            PaymentCallbackOutcome.OrderNotFoundOrInvalidMerchantReference => CreateIpnResponse("01", "Order not found"),
            PaymentCallbackOutcome.AmountMismatch => CreateIpnResponse("04", "Invalid amount"),
            _ => CreateIpnResponse("99", RetryableIpnMessage)
        };
    }

    private static VnPayIpnResponseDto CreateIpnResponse(string responseCode, string message)
    {
        return new VnPayIpnResponseDto
        {
            RspCode = responseCode,
            Message = message
        };
    }

    private static VnPayReturnResponseDto CreateUnverifiedReturnResponse(string message)
    {
        return new VnPayReturnResponseDto
        {
            Success = false,
            PaymentId = null,
            ResponseCode = null,
            Message = message
        };
    }
}
