using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    public interface IRecoveryOptionService
    {
        //phương án thay thế
        Task<RecoveryOptionResponseDto> GetOffersAsync(Guid userId, Guid recoveryId);
        Task<RecoveryOptionResponseDto?> GetOffersByBookingAsync(Guid userId, Guid bookingId);
        Task<RecoveryResultDto> AcceptOptionAsync(Guid userId, AcceptRecoveryDto request, string clientIp);
        Task<RecoveryResultDto> RejectRecoveryAsync(Guid userId, RejectRecoveryDto request);
        Task<bool> ResendRecoveryOptionsNotificationAsync(Guid userId, Guid recoveryId);
        Task<bool> HandlePaymentResultAsync(Guid paymentId);
        Task<int> ReconcileRecoveryPaymentsAsync();

        // Dành cho BookingRecoveryService khi khởi tạo recovery:
        // Rating trung bình của các trung tâm Active (tải một lần cho cả đợt)
        Task<Dictionary<Guid, double?>> LoadCenterRatingsAsync();
        // Tìm sân/slot thay thế, lọc, chấm điểm, tính giá và dựng danh sách option (chưa lưu).
        // Trả về danh sách rỗng nếu không có ứng viên.
        Task<List<RecoveryOptions>> CreateOptionsAsync(
            Guid recoveryId, Bookings booking, Fields originalField, IReadOnlyList<Guid> slotIds,
            DateOnly bookingDate, Dictionary<Guid, double?> ratings);
    }
}
