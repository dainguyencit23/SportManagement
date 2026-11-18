using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

// TODO: owned by teammate; this path is intentionally unavailable until recovery is implemented.
// Một lớp giữ chỗ tạm cho module phục hồi booking (Figure 22, 27, 28, 36e) mà bạn chưa làm.
// Khi Owner hủy booking của Player (Figure 35, nhánh Owner), BookingService gọi IBookingRecoveryService để tạo phương án đổi sân.
// Lớp này chưa làm gì cả, chỉ ném ServiceNotSupportedException (trả HTTP 501).
// Khi bạn hoặc teammate viết module Recovery thật, chỉ cần tạo lớp mới triển khai IBookingRecoveryService rồi thay dòng đăng ký trong Program.cs, sau đó xóa file này.
public sealed class UnavailableBookingRecoveryService : IBookingRecoveryService
{
    public Task HandleOwnerCancellationAsync(Bookings booking, Guid ownerId, string? reason) =>
        throw new ServiceNotSupportedException("Owner cancellation requires the booking recovery module.");
}
