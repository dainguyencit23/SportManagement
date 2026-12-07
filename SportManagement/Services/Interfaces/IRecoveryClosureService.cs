namespace SportManagement.Services.Interfaces
{
    public interface IRecoveryClosureService
    {
        Task<bool> ExpireRecoveryAsync(Guid recoveryId);
        Task<bool> CloseForBookingAsync(Guid bookingId);
        Task ReleaseClaimAsync(Guid recoveryId, Guid? selectedOptionId = null);
        Task<bool> RefundAsync(Guid bookingId, decimal amount, string reason, string idempotencyKey);
        Task<bool> RefundPaymentAsync(Guid paymentId, decimal amount, string reason, string idempotencyKey);
        Task<bool> RefundNetPaidAsync(Guid bookingId, string reason);
        Task<bool> TrySendNotificationAsync(Func<Task> send, string what, Guid id);
    }
}
