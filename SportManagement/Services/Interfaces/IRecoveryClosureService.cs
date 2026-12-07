namespace SportManagement.Services.Interfaces
{
    /// <summary>
    /// Operations shared by the recovery services (close expired recoveries, release claims, refund, notify safely).
    /// </summary>
    public interface IRecoveryClosureService
    {
        // Close an expired recovery (idempotent): Expired + cancel the active booking + notify + refund.
        // A stuck Awaiting recovery past its expiry is first frozen as Failed (payment needs reconciliation) before it is fully closed;
        // call again on a Failed recovery to continue reconciling. Returns true if this call actually closed the recovery.
        Task<bool> ExpireRecoveryAsync(Guid recoveryId);
        // Close only unclaimed offers after another booking workflow has changed the booking state.
        Task<bool> CloseForBookingAsync(Guid bookingId);
        // Release an AwaitingUserConfirmation claim -> OptionsAvailable (best effort, does not throw)
        Task ReleaseClaimAsync(Guid recoveryId, Guid? selectedOptionId = null);
        // Refund exactly the requested amount; a failure does not break the completed business operation.
        Task<bool> RefundAsync(Guid bookingId, decimal amount, string reason, string idempotencyKey);
        Task<bool> RefundPaymentAsync(Guid paymentId, decimal amount, string reason, string idempotencyKey);
        // Refund the booking's full net paid amount (does not throw, logs Critical on failure)
        Task<bool> RefundNetPaidAsync(Guid bookingId, string reason);
        // Send a notification whose failure must not break or block the business operation; returns false if sending failed
        Task<bool> TrySendNotificationAsync(Func<Task> send, string what, Guid id);
    }
}
