/*
 * Stores mock payment/refund state for the lifetime of the running application.
 * Real VNPay owns transaction state remotely; this in-memory store only models it for local development and tests.
 * Data is lost when the process restarts, so it must never be treated as production payment history.
 */
using System.Collections.Concurrent;
using SportManagement.DTOs.Payments.Gateway;

namespace SportManagement.Services.Implements;

public sealed class InMemoryGatewayTransactionStore
{
    private readonly ConcurrentDictionary<string, StoredGatewayTransaction> _transactions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, StoredGatewayRefund> _refunds = new();
    private readonly ConcurrentDictionary<Guid, object> _refundLocks = new();

 
    public StoredGatewayTransaction GetOrAddPayment(
        Guid paymentId,
        GatewayPaymentRequest request,
        Func<StoredGatewayTransaction> createTransaction)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(createTransaction);
        var stored = _transactions.GetOrAdd(paymentId.ToString("N"), _ => createTransaction());

        if (stored.Request.Amount != request.Amount ||
            !string.Equals(stored.Request.OrderInfo, request.OrderInfo, StringComparison.Ordinal) ||
            stored.Request.CreatedAtUtc != request.CreatedAtUtc ||
            stored.Request.ExpiresAtUtc != request.ExpiresAtUtc)
        {
            throw new InvalidOperationException("PaymentId was already used with different parameters");
        }

        return stored;
    }

    public bool TryGetTransaction(string merchantReference, out StoredGatewayTransaction? transaction)
    {
        return _transactions.TryGetValue(merchantReference, out transaction);
    }

    public object GetRefundLock(Guid refundId)
    {
        return _refundLocks.GetOrAdd(refundId, static _ => new object());
    }

    public bool TryGetRefund(Guid refundId, out StoredGatewayRefund? refund)
    {
        return _refunds.TryGetValue(refundId, out refund);
    }

    public void SaveRefund(GatewayRefundRequest request, GatewayRefundResult result)
    {
        _refunds.TryAdd(request.RefundId, new StoredGatewayRefund
        {
            MerchantReference = request.MerchantReference,
            GatewayTransactionNo = request.GatewayTransactionNo,
            TransactionDateUtc = request.TransactionDateUtc,
            Amount = request.Amount,
            IsFullRefund = request.IsFullRefund,
            Result = CopyRefundResult(result)
        });
    }

    public static GatewayRefundResult CopyRefundResult(GatewayRefundResult result)
    {
        return new GatewayRefundResult
        {
            Status = result.Status,
            ResponseCode = result.ResponseCode,
            Message = result.Message,
            ProcessedAtUtc = result.ProcessedAtUtc,
            GatewayTransactionNo = result.GatewayTransactionNo
        };
    }
}

public sealed class StoredGatewayRefund
{
    public string MerchantReference { get; init; } = string.Empty;
    public string GatewayTransactionNo { get; init; } = string.Empty;
    public DateTime TransactionDateUtc { get; init; }
    public decimal Amount { get; init; }
    public bool IsFullRefund { get; init; }
    public GatewayRefundResult Result { get; set; } = new();
}

public sealed class StoredGatewayTransaction
{
    public object SyncRoot { get; } = new();
    public GatewayPaymentRequest Request { get; init; } = new();
    public GatewayPaymentResult PaymentResult { get; init; } = new();
    public GatewayTransactionStatus Status { get; set; } = GatewayTransactionStatus.Pending;
    public string? GatewayTransactionNo { get; set; }
    public string? ResponseCode { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public IReadOnlyDictionary<string, string>? FinalCallbackParameters { get; set; }
    public decimal RefundedAmount { get; set; }
}
