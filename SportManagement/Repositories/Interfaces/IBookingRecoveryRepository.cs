using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingRecoveryRepository
    {
        Task<BookingRecoveries?> GetByIdAsync(Guid id);
        Task<BookingRecoveries?> GetByBookingIdAsync(Guid bookingId);
        Task<RecoveryOptions?> GetOptionByIdNoTrackingAsync(Guid optionId);
        Task<bool> HasActiveRecoveryAsync(Guid bookingId);
        // Recovery đang ở một trạng thái (cũ nhất trước), dùng cho job đối soát recovery Failed
        Task<IReadOnlyList<BookingRecoveries>> GetByStatusAsync(BookingRecoveryStatus status, int take);
        Task<IEnumerable<BookingRecoveries>> GetExpiredAsync(DateTime currentTime);
        Task AddAsync(BookingRecoveries recovery);
        Task UpdateAsync(BookingRecoveries recovery);

        // Chuyển trạng thái có điều kiện bằng một câu UPDATE: chỉ một request thắng khi nhiều request cùng lúc.
        //  from: các trạng thái hiện tại được phép
        //  expiresAtOnOrBefore: chỉ chuyển khi ExpiresAt <= mốc này (dùng khi hết hạn)
        //  notExpiredAt: chỉ chuyển khi ExpiresAt null hoặc ExpiresAt > mốc này (dùng khi Player chấp nhận)
        Task<bool> TryTransitionAsync(Guid recoveryId, IReadOnlyCollection<BookingRecoveryStatus> from,
            BookingRecoveryStatus to, DateTime? resolvedAt,
            DateTime? expiresAtOnOrBefore = null, DateTime? notExpiredAt = null);

        // Đổi trạng thái hàng loạt các option của một recovery
        Task<int> SetOptionsStatusAsync(Guid recoveryId, RecoveryOptionStatus from, RecoveryOptionStatus to);
        // Claim option bằng UPDATE có điều kiện: chỉ thành công khi option thuộc đúng recovery và còn Available
        Task<bool> TrySelectOptionAsync(Guid recoveryId, Guid optionId);
        // Các option còn Available khác của recovery -> Rejected
        Task RejectOtherOptionsAsync(Guid recoveryId, Guid selectedOptionId);
        // Recovery đã đóng (theo trạng thái) có ResolvedAt từ mốc này trở đi, kèm Booking; dùng cho việc thử lại hoàn tiền
        Task<IReadOnlyList<BookingRecoveries>> GetResolvedSinceAsync(DateTime sinceUtc, IReadOnlyCollection<BookingRecoveryStatus> statuses);
        Task<bool> HasUnresolvedPaymentsAsync(Guid recoveryId);
        Task<bool> MarkOptionUnavailableAsync(Guid optionId);
    }
}
