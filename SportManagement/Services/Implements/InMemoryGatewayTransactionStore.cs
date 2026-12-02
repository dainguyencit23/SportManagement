/*
 * Stores mock payment/refund state for the lifetime of the running application.
 * Real VNPay owns transaction state remotely; this in-memory store only models it for local development and tests.
 * Data is lost when the process restarts, so it must never be treated as production payment history.
 */
using System.Collections.Concurrent;
using SportManagement.DTOs.Payments.Gateway;

namespace SportManagement.Services.Implements;

/// <summary>Provides thread-safe, process-local transaction storage for MockVnPayGateway.</summary>
/// <remarks>Transactions, refund results, and locks are unbounded, process-local, and lost on restart; this is acceptable only for the Development mock.</remarks>
public sealed class InMemoryGatewayTransactionStore
{
    /// <summary>Stores mock transactions under the normalized merchant reference.</summary>
    private readonly ConcurrentDictionary<string, StoredGatewayTransaction> _transactions = new(StringComparer.Ordinal);

    /// <summary>Stores each refund's idempotency parameters and mutable outcome for reconciliation.</summary>
    private readonly ConcurrentDictionary<Guid, StoredGatewayRefund> _refunds = new();

    /// <summary>Provides a cross-transaction lock per RefundId so the same key cannot execute concurrently twice.</summary>
    private readonly ConcurrentDictionary<Guid, object> _refundLocks = new();

    /// <summary>Atomically gets or inserts a payment, then verifies that its idempotency parameters match.</summary>
    /// <param name="paymentId">The application payment idempotency key.</param>
    /// <param name="request">The normalized caller values used to detect conflicting reuse; ClientIp is intentionally ignored.</param>
    /// <param name="createTransaction">Factory for the first transaction state when the key is not already present.</param>
    /// <returns>The stored transaction when the key is new or is repeated with identical values.</returns>
    /// <exception cref="InvalidOperationException">The PaymentId already exists with different amount, order, or timestamps.</exception>
    public StoredGatewayTransaction GetOrAddPayment(
        Guid paymentId,
        GatewayPaymentRequest request,
        Func<StoredGatewayTransaction> createTransaction)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(createTransaction);
        var stored = _transactions.GetOrAdd(paymentId.ToString("N"), _ => createTransaction());

        // GetOrAdd publishes one request snapshot atomically; every racing caller compares against the same winner.
        if (stored.Request.Amount != request.Amount ||
            !string.Equals(stored.Request.OrderInfo, request.OrderInfo, StringComparison.Ordinal) ||
            stored.Request.CreatedAtUtc != request.CreatedAtUtc ||
            stored.Request.ExpiresAtUtc != request.ExpiresAtUtc)
        {
            throw new InvalidOperationException("PaymentId was already used with different parameters");
        }

        return stored;
    }

    /// <summary>Finds a mock transaction by its 32-character merchant reference.</summary>
    /// <param name="merchantReference">The PaymentId in N format.</param>
    /// <param name="transaction">Receives the stored transaction when found.</param>
    /// <returns>True when a transaction exists; otherwise false.</returns>
    public bool TryGetTransaction(string merchantReference, out StoredGatewayTransaction? transaction)
    {
        return _transactions.TryGetValue(merchantReference, out transaction);
    }

    /// <summary>Gets the stable lock object for a RefundId across all transactions.</summary>
    /// <param name="refundId">The application refund idempotency key.</param>
    /// <returns>An object that serializes concurrent uses of the same refund ID.</returns>
    public object GetRefundLock(Guid refundId)
    {
        return _refundLocks.GetOrAdd(refundId, static _ => new object());
    }

    /// <summary>Finds the stored request identity and current outcome for a refund ID.</summary>
    /// <param name="refundId">The application refund idempotency key.</param>
    /// <param name="refund">Receives the stored refund when the gateway has seen the ID.</param>
    /// <returns>True when the refund ID has a stored result; otherwise false.</returns>
    public bool TryGetRefund(Guid refundId, out StoredGatewayRefund? refund)
    {
        return _refunds.TryGetValue(refundId, out refund);
    }

    /// <summary>Saves the first request identity and outcome for a refund idempotency key.</summary>
    /// <param name="request">The original refund request, including its VND amount and UTC transaction date.</param>
    /// <param name="result">The current business outcome returned to RefundService.</param>
    public void SaveRefund(GatewayRefundRequest request, GatewayRefundResult result)
    {
        _refunds.TryAdd(request.RefundId, new StoredGatewayRefund
        {
            MerchantReference = request.MerchantReference,
            // ADDED: Keep the original gateway transaction binding so RefundId replay cannot cross transactions.
            GatewayTransactionNo = request.GatewayTransactionNo,
            TransactionDateUtc = request.TransactionDateUtc,
            Amount = request.Amount,
            IsFullRefund = request.IsFullRefund,
            Result = CopyRefundResult(result)
        });
    }

    /// <summary>Copies a mutable result so callers cannot mutate the outcome retained for idempotency and queries.</summary>
    /// <param name="result">The stored or newly calculated refund outcome.</param>
    /// <returns>An independent result with the same status, code, message, UTC time, and transaction number.</returns>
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

/// <summary>Retains the identity and current result of one idempotent mock refund.</summary>
public sealed class StoredGatewayRefund
{
    /// <summary>Gets the original merchant reference used for refund identity validation.</summary>
    public string MerchantReference { get; init; } = string.Empty;

    /// <summary>Gets the original gateway transaction number bound to this refund ID.</summary>
    // ADDED: Preserve this value for complete refund replay identity checks.
    public string GatewayTransactionNo { get; init; } = string.Empty;

    /// <summary>Gets the original payment creation time normalized to UTC.</summary>
    public DateTime TransactionDateUtc { get; init; }

    /// <summary>Gets the reserved refund amount in whole VND.</summary>
    public decimal Amount { get; init; }

    /// <summary>Gets whether the request represented a full refund of the remaining refundable amount.</summary>
    public bool IsFullRefund { get; init; }

    /// <summary>Gets or sets the current refund outcome, updated under the refund and transaction locks.</summary>
    public GatewayRefundResult Result { get; set; } = new();
}

/// <summary>Holds the mutable, mock-only state of one payment and protects its refundable balance.</summary>
public sealed class StoredGatewayTransaction
{
    /// <summary>Gets the lock used to serialize payment completion and refundable-amount checks.</summary>
    public object SyncRoot { get; } = new();

    /// <summary>Gets the immutable input used to create the payment, including its whole-VND amount and UTC timestamps.</summary>
    public GatewayPaymentRequest Request { get; init; } = new();

    /// <summary>Gets the first signed payment URL returned for this PaymentId.</summary>
    public GatewayPaymentResult PaymentResult { get; init; } = new();

    /// <summary>Gets or sets the current mock transaction state.</summary>
    public GatewayTransactionStatus Status { get; set; } = GatewayTransactionStatus.Pending;

    /// <summary>Gets or sets the gateway-like transaction number created when the player chooses a result.</summary>
    public string? GatewayTransactionNo { get; set; }

    /// <summary>Gets or sets the response code selected on the mock page.</summary>
    public string? ResponseCode { get; set; }

    /// <summary>Gets or sets the UTC payment time when the mock result is successful.</summary>
    public DateTime? PaidAtUtc { get; set; }

    /// <summary>Gets or sets the exact signed callback values so repeating a mock action reuses its first result.</summary>
    public IReadOnlyDictionary<string, string>? FinalCallbackParameters { get; set; }

    /// <summary>Gets or sets the cumulative successful VND refund amount guarded by SyncRoot.</summary>
    public decimal RefundedAmount { get; set; }
}
