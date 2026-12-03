namespace SportManagement.Services.Interfaces
{
    /// <summary>
    /// Thao tác dùng chung của các service recovery (đóng recovery quá hạn, nhả claim, hoàn tiền, thông báo an toàn).
    /// </summary>
    public interface IRecoveryClosureService
    {
        // Đóng một recovery quá hạn (idempotent): Expired + hủy booking còn hiệu lực + thông báo + hoàn tiền.
        // Recovery Awaiting treo quá hạn được đóng băng sang Failed (cần đối soát khoản thu) rồi mới đóng hẳn;
        // gọi lại trên recovery Failed để đối soát tiếp. Trả về true nếu lần gọi này thực sự đóng recovery.
        Task<bool> ExpireRecoveryAsync(Guid recoveryId);
        // Close only unclaimed offers after another booking workflow has changed the booking state.
        Task<bool> CloseForBookingAsync(Guid bookingId);
        // Nhả claim AwaitingUserConfirmation -> OptionsAvailable (best effort, không ném lỗi)
        Task ReleaseClaimAsync(Guid recoveryId, Guid? selectedOptionId = null);
        // Hoàn đúng số tiền yêu cầu; lỗi không làm hỏng nghiệp vụ đã hoàn tất.
        Task<bool> RefundAsync(Guid bookingId, decimal amount, string reason, string idempotencyKey);
        Task<bool> RefundPaymentAsync(Guid paymentId, decimal amount, string reason, string idempotencyKey);
        // Hoàn toàn bộ net paid của booking (không ném lỗi, ghi log Critical nếu thất bại)
        Task<bool> RefundNetPaidAsync(Guid bookingId, string reason);
        // Gửi thông báo mà lỗi không được làm hỏng hay chặn nghiệp vụ; trả về false nếu gửi lỗi
        Task<bool> TrySendNotificationAsync(Func<Task> send, string what, Guid id);
    }
}
