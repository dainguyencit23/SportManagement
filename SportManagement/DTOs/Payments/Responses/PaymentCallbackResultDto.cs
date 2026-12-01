using SportManagement.Models;

namespace SportManagement.DTOs.Payments.Responses;

/// <summary>Describes the outcome of processing a verified gateway callback.</summary>
public sealed class PaymentCallbackResultDto
{
    /// <summary>Gets or sets the callback processing outcome.</summary>
    public PaymentCallbackOutcome Outcome { get; set; }

    /// <summary>Gets or sets the application payment identifier, when resolved.</summary>
    public Guid? PaymentId { get; set; }

    /// <summary>Gets or sets the resulting payment state, when available.</summary>
    public PaymentStatus? Status { get; set; }

    /// <summary>Gets or sets the gateway response code, when trusted.</summary>
    public string? GatewayResponseCode { get; set; }

    /// <summary>Gets or sets a safe description of the callback outcome.</summary>
    public string Message { get; set; } = string.Empty;
}

/// <summary>Identifies the processing result that a controller can map to a gateway response.</summary>
public enum PaymentCallbackOutcome
{
    /// <summary>The callback was applied.</summary>
    Processed,
    /// <summary>The payment was already processed or the callback was ignored for its current state.</summary>
    AlreadyProcessed,
    /// <summary>The callback signature or merchant account was invalid.</summary>
    InvalidSignature,
    /// <summary>The merchant reference is invalid or does not identify a payment.</summary>
    OrderNotFoundOrInvalidMerchantReference,
    /// <summary>The callback amount does not equal the stored payment amount.</summary>
    AmountMismatch,
    /// <summary>An unexpected error prevented callback processing.</summary>
    Error
}
