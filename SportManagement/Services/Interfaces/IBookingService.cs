using SportManagement.DTOs.Bookings.Requests;
using SportManagement.DTOs.Bookings.Responses;
using SportManagement.DTOs.Page;
namespace SportManagement.Services.Interfaces
{
    public interface IBookingService
    {
        Task<BookingDetailDto> CreateAsync(Guid userId, CreateBookingDto request);
        Task<BookingDetailDto> GetByIdAsync(Guid bookingId, Guid requesterId);
        Task<PagedResultDto<BookingResponseDto>> GetByUserAsync(Guid userId, PaginationParams pagination);
        Task<PagedResultDto<BookingResponseDto>> GetAllAsync(PaginationParams pagination);
        Task<BookingDetailDto> UpdateAsync(Guid bookingId, Guid userId, UpdateBookingDto request);
        Task<BookingDetailDto> ConfirmAsync(Guid bookingId, Guid ownerId);
        Task ConfirmAfterPaymentAsync(Guid bookingId);
        Task<BookingDetailDto> CompleteAsync(Guid bookingId, Guid ownerId);
        Task<BookingResponseDto> CheckInAsync(Guid bookingId, Guid ownerId, string checkInCode);
        Task<BookingDetailDto> MarkNoShowAsync(Guid bookingId, Guid ownerId);
        Task<int> ExpireUnpaidPendingAsync();
        Task<BookingDetailDto> CancelAsync(Guid bookingId, Guid userId, string reason);
        Task<BookingCancellationEligibilityDto> CanCancelAsync(Guid bookingId, Guid userId);
        Task<BookingDetailDto> RejectAsync(Guid bookingId, Guid ownerId, string reason);
        Task<BookingDetailDto> CancelByOwnerAsync(Guid bookingId, Guid ownerId, string reason);
        Task<PagedResultDto<OwnerBookingRowDto>> GetByOwnerAsync(Guid ownerId, OwnerBookingQueryDto query);
        Task<PagedResultDto<OwnerBookingRowDto>> GetForAdminAsync(OwnerBookingQueryDto query);
        Task<OwnerBookingRowDto> GetByCheckInCodeAsync(Guid ownerId, string checkInCode);

    }
}