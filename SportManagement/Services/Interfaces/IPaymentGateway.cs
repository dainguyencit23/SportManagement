/*
 * Defines the adapter boundary called by PaymentService and RefundService for remote payment operations.
 * Its contracts are VNPay-shaped, while MockVnPayGateway simulates VNPay locally and no live account is used.
 * Replacing the mock with the sandbox requires a new adapter, not changes to business services or these contracts.
 */
using SportManagement.DTOs.Payments.Gateway;
using SportManagement.Services.Exceptions;

namespace SportManagement.Services.Interfaces;

/// <summary>Provides payment, callback-verification, transaction-query, and refund operations for service callers.</summary>
/// <remarks>
/// RULE: Interface amounts are decimal VND, never VNPay's x100 integer; an adapter performs that conversion in one place.
/// RULE: Interface timestamps are UTC; an adapter performs the GMT+7 conversion in one place.
/// RULE: Business failures are returned as results with response codes. Only infrastructure failures throw
/// <see cref="PaymentGatewayUnavailableException"/>.
/// RULE: Pending is not Failed. Verify a Pending refund with <see cref="QueryRefundAsync"/>; verify a Pending or unknown
/// payment with <see cref="QueryAsync"/>. QueryAsync reports only the original payment, never a refund.
/// RULE: PaymentId and RefundId are idempotency keys; repeating an identical key returns its earlier result.
/// TEAM-DECISION: PaymentService must reject fractional VND before calling CreatePaymentAsync; this adapter also rejects it.
/// </remarks>
public interface IPaymentGateway
{
    /// <summary>Creates or retrieves the idempotent payment instruction used by PaymentService.CreatePaymentAsync.</summary>
    /// <param name="request">Payment identity, amount in whole VND, client IP, and non-default creation/expiry timestamps.</param>
    /// <returns>A merchant reference, signed payment URL, and the caller-provided UTC expiry.</returns>
    /// <exception cref="ArgumentException">The payment ID, whole-VND amount, input text, or UTC timestamps are invalid.</exception>
    /// <exception cref="InvalidOperationException">The PaymentId was already used with different parameters, or required gateway configuration is invalid.</exception>
    /// <exception cref="PaymentGatewayUnavailableException">A real adapter cannot obtain a payment response because of infrastructure failure.</exception>
    Task<GatewayPaymentResult> CreatePaymentAsync(GatewayPaymentRequest request);

    /// <summary>Verifies callback values before PaymentService.HandleGatewayCallbackAsync trusts any of them.</summary>
    /// <param name="parameters">ALL raw vnp_ query parameters, including vnp_SecureHash, for example copied from Request.Query.</param>
    /// <returns>A result whose fields other than IsSignatureValid must be ignored when it is false. False also means the
    /// parameter set was unacceptable (for example missing/invalid signature, malformed amount, or duplicate names).</returns>
    /// <remarks>One flag represents both conditions so callers have one safe trust decision and never consume malformed data.</remarks>
    /// <exception cref="InvalidOperationException">Required signing configuration is missing.</exception>
    /// <exception cref="PaymentGatewayUnavailableException">A real adapter cannot verify the callback due to infrastructure failure.</exception>
    Task<GatewayCallbackResult> VerifyCallbackAsync(IReadOnlyDictionary<string, string> parameters);

    /// <summary>Queries the current transaction state for PaymentService or RefundService.</summary>
    /// <param name="request">The merchant reference and original transaction creation timestamp in UTC.</param>
    /// <returns>NotFound, Pending, Succeeded, or Failed for the original payment and any available amount/code/UTC payment time;
    /// it never reports refund status.</returns>
    /// <exception cref="ArgumentException">The merchant reference or UTC transaction date is invalid.</exception>
    /// <exception cref="InvalidOperationException">Required gateway configuration is missing.</exception>
    /// <exception cref="PaymentGatewayUnavailableException">The query failed due to a network, timeout, or gateway infrastructure error.</exception>
    Task<GatewayTransactionResult> QueryAsync(GatewayQueryRequest request);

    // TEAM-DECISION: QueryRefundAsync is separate because QueryAsync reports only the original payment, never refund status.
    /// <summary>Queries the status of an earlier refund without submitting another refund operation.</summary>
    /// <param name="request">The RefundId, original merchant reference, and original transaction creation time in UTC.</param>
    /// <returns>The stored Succeeded, Failed, or Pending result; NotFound means this gateway has never seen the RefundId.</returns>
    /// <exception cref="ArgumentException">The refund ID, merchant reference, or UTC transaction date is invalid.</exception>
    /// <exception cref="InvalidOperationException">The query identity conflicts with the stored refund or configuration is invalid.</exception>
    /// <exception cref="PaymentGatewayUnavailableException">A real adapter cannot determine the refund state due to infrastructure failure.</exception>
    Task<GatewayRefundResult> QueryRefundAsync(GatewayRefundQueryRequest request);

    /// <summary>Requests a gateway refund after RefundService has applied business and admin-approval rules.</summary>
    /// <param name="request">Refund identity, original transaction data, amount in VND, reason, and requester.</param>
    /// <returns>Succeeded, Failed, or Pending with a response code; Pending must not be retried as a failure.</returns>
    /// <exception cref="ArgumentException">The refund ID, amount, reference, or UTC transaction date is invalid.</exception>
    /// <exception cref="InvalidOperationException">The transaction is ineligible or required gateway configuration is missing.</exception>
    /// <exception cref="PaymentGatewayUnavailableException">A real adapter cannot determine a result due to infrastructure failure; callers must query before retrying.</exception>
    /// <remarks>In production, a refund reaches the gateway only after an administrator approves it in RefundService.</remarks>
    Task<GatewayRefundResult> RefundAsync(GatewayRefundRequest request);
}
