namespace SportManagement.DTOs.Payments.Gateway;

public sealed class GatewayPaymentRequest
{
    public Guid PaymentId { get; set; }
    public decimal Amount { get; set; }
    public string OrderInfo { get; set; } = string.Empty;
    public string ClientIp { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
public sealed class GatewayPaymentResult
{
    public string MerchantReference { get; set; } = string.Empty;
    public string PaymentUrl { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
}
public sealed class GatewayCallbackResult
{
    public bool IsSignatureValid { get; set; }
    public string? MerchantReference { get; set; }
    public decimal? Amount { get; set; }
    public bool IsSuccess { get; set; }
    public string? GatewayTransactionNo { get; set; }
    public string? ResponseCode { get; set; }
    public string? BankCode { get; set; }
    public DateTime? PaidAtUtc { get; set; }
}
public sealed class GatewayQueryRequest
{
    public string MerchantReference { get; set; } = string.Empty;
    public DateTime TransactionDateUtc { get; set; }
}
public sealed class GatewayTransactionResult
{
    public GatewayTransactionStatus Status { get; set; }
    public decimal? Amount { get; set; }
    public string? GatewayTransactionNo { get; set; }
    public string? ResponseCode { get; set; }
    public DateTime? PaidAtUtc { get; set; }
}
public enum GatewayTransactionStatus
{
    NotFound,
    Pending,
    Succeeded,
    Failed
}
public sealed class GatewayRefundRequest
{
    public Guid RefundId { get; set; }
    public string MerchantReference { get; set; } = string.Empty;
    public string GatewayTransactionNo { get; set; } = string.Empty;
    public DateTime TransactionDateUtc { get; set; }
    public decimal Amount { get; set; }
    public bool IsFullRefund { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string RequestedBy { get; set; } = string.Empty;
}
public sealed class GatewayRefundResult
{
    public GatewayRefundStatus Status { get; set; }
    public string ResponseCode { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime? ProcessedAtUtc { get; set; }
    public string GatewayTransactionNo { get; set; } = string.Empty;
}
public enum GatewayRefundStatus
{
    Succeeded,
    Failed,
    Pending,
    NotFound
}
public sealed class GatewayRefundQueryRequest
{
    public Guid RefundId { get; set; }
    public string MerchantReference { get; set; } = string.Empty;
    public DateTime TransactionDateUtc { get; set; }
}
public sealed class MockPaymentPageInfo
{
    public bool IsValid { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool IsExpired { get; set; }
    public string OrderInfo { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
public sealed class MockPaymentPageResponse
{
    public string OrderInfo { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public bool IsExpired { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid? BookingId { get; set; }
}
public sealed class MockPaymentCompleteRequest
{
    public Dictionary<string, string> Parameters { get; set; } = new(StringComparer.Ordinal);
    public string ResponseCode { get; set; } = string.Empty;
}
public sealed class MockPaymentCompleteResponse
{
    public string ReturnUrl { get; set; } = string.Empty;
}
