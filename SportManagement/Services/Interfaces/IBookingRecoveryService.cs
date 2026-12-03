using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Fields.Requests;
using SportManagement.DTOs.Fields.Responses;

namespace SportManagement.Services.Interfaces
{
    public interface IBookingRecoveryService
    {
        Task<CloseFieldResultDto> CloseFieldAsync(Guid ownerId, CloseFieldDto request);
        //tìm phương án thay thế
        Task<RecoveryResultDto> FindReplacementOptionsAsync(Guid ownerId, Guid bookingId, string reason);
        // Xem / chấp nhận phương án thay thế: xem IRecoveryOptionService
        Task<int> ExpireOverdueRecoveriesAsync();
        // Job: thử lại hoàn tiền cho booking đã bị recovery hủy mà tiền chưa được hoàn đủ (lỗi mạng, crash...).
        // Dùng lại đúng idempotency key của lần đầu. Trả về số booking đã hoàn đủ tiền trong lượt này.
        Task<int> RetryPendingRefundsAsync();
    }
}
