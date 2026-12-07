using SportManagement.Models;

namespace SportManagement.DTOs.Payments.Responses;

public sealed class PaymentCallbackResultDto
{
    public PaymentCallbackOutcome Outcome { get; set; }
    public Guid? PaymentId { get; set; }
    public PaymentStatus? Status { get; set; }
    public string? GatewayResponseCode { get; set; }
    public string Message { get; set; } = string.Empty;
}

public enum PaymentCallbackOutcome
{
    Processed,
    AlreadyProcessed,
    InvalidSignature,
    OrderNotFoundOrInvalidMerchantReference,
    AmountMismatch,
    Error
}
