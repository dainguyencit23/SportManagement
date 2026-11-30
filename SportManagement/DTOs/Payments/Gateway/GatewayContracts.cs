/*
 * Gateway contracts used between PaymentService/RefundService and the payment adapter.
 * They carry VNPay-shaped fields while keeping HTTP, database, and business-service dependencies out.
 * VNPay x100 amount encoding, GMT+7 formatting, and the real sandbox transport remain adapter concerns.
 */
namespace SportManagement.DTOs.Payments.Gateway;

/// <summary>Describes a payment instruction passed by PaymentService to any payment gateway adapter.</summary>
public sealed class GatewayPaymentRequest
{
    /// <summary>Gets or sets the application payment ID, used as the idempotency key and VNPay merchant reference.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>Gets or sets the positive payment amount in whole VND, not VNPay's x100 integer representation.</summary>
    public decimal Amount { get; set; }

    /// <summary>Gets or sets the merchant-readable order description submitted to the gateway.</summary>
    public string OrderInfo { get; set; } = string.Empty;

    /// <summary>Gets or sets the client's IP address formatted for the gateway request.</summary>
    public string ClientIp { get; set; } = string.Empty;

    /// <summary>Gets or sets the caller-supplied payment creation timestamp; PaymentService must provide it even though Payments.CreatedAt is nullable.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Gets or sets the caller-supplied non-default expiry later than CreatedAtUtc; UTC or Unspecified is interpreted as UTC.</summary>
    public DateTime ExpiresAtUtc { get; set; }
}

/// <summary>Describes the signed payment link returned to PaymentService after creating a payment.</summary>
public sealed class GatewayPaymentResult
{
    /// <summary>Gets or sets the unique merchant reference, represented by PaymentId in N format.</summary>
    public string MerchantReference { get; set; } = string.Empty;

    /// <summary>Gets or sets the browser URL containing the signed VNPay-shaped payment parameters.</summary>
    public string PaymentUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC expiration timestamp supplied by the caller.</summary>
    public DateTime ExpiresAtUtc { get; set; }
}

/// <summary>Describes verified VNPay callback values; values other than IsSignatureValid are untrusted when it is false.</summary>
public sealed class GatewayCallbackResult
{
    /// <summary>Gets or sets whether the raw callback signature was valid.</summary>
    public bool IsSignatureValid { get; set; }

    /// <summary>Gets or sets the merchant reference, or null when the callback is invalid or omits it.</summary>
    public string? MerchantReference { get; set; }

    /// <summary>Gets or sets the payment amount in VND, or null when the callback is invalid or malformed.</summary>
    public decimal? Amount { get; set; }

    /// <summary>Gets or sets whether both VNPay response and transaction status codes indicate success.</summary>
    public bool IsSuccess { get; set; }

    /// <summary>Gets or sets the gateway transaction number, or null when unavailable.</summary>
    public string? GatewayTransactionNo { get; set; }

    /// <summary>Gets or sets the VNPay response code, or null when unavailable.</summary>
    public string? ResponseCode { get; set; }

    /// <summary>Gets or sets the acquiring bank code, or null when unavailable.</summary>
    public string? BankCode { get; set; }

    /// <summary>Gets or sets the payment timestamp converted to UTC, or null when unavailable.</summary>
    public DateTime? PaidAtUtc { get; set; }
}

/// <summary>Identifies a payment for a gateway status lookup.</summary>
public sealed class GatewayQueryRequest
{
    /// <summary>Gets or sets the merchant reference assigned to the original payment.</summary>
    public string MerchantReference { get; set; } = string.Empty;

    /// <summary>Gets or sets the original payment creation timestamp in UTC for VNPay query/refund matching.</summary>
    public DateTime TransactionDateUtc { get; set; }
}

/// <summary>Represents the outcome of querying a gateway transaction.</summary>
public sealed class GatewayTransactionResult
{
    /// <summary>Gets or sets whether the payment was not found, remains pending, succeeded, or failed.</summary>
    public GatewayTransactionStatus Status { get; set; }

    /// <summary>Gets or sets the transaction amount in VND, or null when the transaction was not found.</summary>
    public decimal? Amount { get; set; }

    /// <summary>Gets or sets the gateway transaction number, or null when unavailable.</summary>
    public string? GatewayTransactionNo { get; set; }

    /// <summary>Gets or sets the VNPay response code, or null when unavailable.</summary>
    public string? ResponseCode { get; set; }

    /// <summary>Gets or sets the successful payment timestamp in UTC, or null when unpaid.</summary>
    public DateTime? PaidAtUtc { get; set; }
}

/// <summary>Identifies the state returned by a gateway transaction query.</summary>
public enum GatewayTransactionStatus
{
    /// <summary>No transaction matching the merchant reference exists.</summary>
    NotFound,
    /// <summary>The gateway has not completed the transaction.</summary>
    Pending,
    /// <summary>The gateway reports a successful payment.</summary>
    Succeeded,
    /// <summary>The gateway reports a declined, expired, or cancelled payment.</summary>
    Failed
}

/// <summary>Describes a refund instruction passed by RefundService to a payment gateway adapter.</summary>
public sealed class GatewayRefundRequest
{
    /// <summary>Gets or sets the application refund ID, used as the refund idempotency key.</summary>
    public Guid RefundId { get; set; }

    /// <summary>Gets or sets the merchant reference assigned to the original payment.</summary>
    public string MerchantReference { get; set; } = string.Empty;

    /// <summary>Gets or sets the original gateway transaction number.</summary>
    public string GatewayTransactionNo { get; set; } = string.Empty;

    /// <summary>Gets or sets the original payment creation timestamp in UTC, not the refund request time.</summary>
    public DateTime TransactionDateUtc { get; set; }

    /// <summary>Gets or sets the refund amount in VND, not VNPay's x100 integer representation.</summary>
    public decimal Amount { get; set; }

    /// <summary>Gets or sets whether this request is intended to refund the entire remaining refundable amount.</summary>
    public bool IsFullRefund { get; set; }

    /// <summary>Gets or sets the explanation sent with the gateway refund instruction.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Gets or sets the user or system identity requesting the refund.</summary>
    public string RequestedBy { get; set; } = string.Empty;
}

/// <summary>Describes a gateway refund outcome without converting uncertain Pending outcomes into failures.</summary>
public sealed class GatewayRefundResult
{
    /// <summary>Gets or sets whether the refund succeeded, failed as a business outcome, or remains pending.</summary>
    public GatewayRefundStatus Status { get; set; }

    /// <summary>Gets or sets the gateway response code associated with the refund result.</summary>
    public string ResponseCode { get; set; } = string.Empty;

    /// <summary>Gets or sets a human-readable gateway or mock result message.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC processing time, or null when a scripted outcome remains pending.</summary>
    public DateTime? ProcessedAtUtc { get; set; }

    /// <summary>Gets or sets the original gateway transaction number associated with this refund.</summary>
    public string GatewayTransactionNo { get; set; } = string.Empty;
}

/// <summary>Identifies the state returned by a gateway refund operation.</summary>
public enum GatewayRefundStatus
{
    /// <summary>The refund was accepted and completed.</summary>
    Succeeded,
    /// <summary>The gateway definitively rejected or failed the refund.</summary>
    Failed,
    /// <summary>The outcome is unknown or not final; callers must verify before retrying.</summary>
    Pending,
    /// <summary>The gateway has never seen this RefundId; sending it is safe.</summary>
    NotFound
}

/// <summary>Identifies a refund when checking its gateway status without submitting it again.</summary>
public sealed class GatewayRefundQueryRequest
{
    /// <summary>Gets or sets the application refund ID used for the idempotent refund operation.</summary>
    public Guid RefundId { get; set; }

    /// <summary>Gets or sets the merchant reference of the original payment.</summary>
    public string MerchantReference { get; set; } = string.Empty;

    /// <summary>Gets or sets the original payment creation timestamp in UTC.</summary>
    public DateTime TransactionDateUtc { get; set; }
}

/// <summary>Contains the display-safe values needed by the Development-only mock payment page.</summary>
public sealed class MockPaymentPageInfo
{
    /// <summary>Gets or sets whether the signed payment-link parameters and expiry were accepted.</summary>
    public bool IsValid { get; set; }

    /// <summary>Gets or sets the validation message shown when the payment link is rejected.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the signed payment link has passed its UTC expiry timestamp.</summary>
    public bool IsExpired { get; set; }

    /// <summary>Gets or sets the signed order description to display after HTML encoding.</summary>
    public string OrderInfo { get; set; } = string.Empty;

    /// <summary>Gets or sets the amount in VND to display after HTML encoding.</summary>
    public decimal Amount { get; set; }

    /// <summary>Gets or sets the expiry in UTC to display.</summary>
    public DateTime ExpiresAtUtc { get; set; }
}
