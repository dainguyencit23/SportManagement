using SportManagement.DTOs.Bookings.Requests;
using SportManagement.DTOs.Bookings.Responses;
using SportManagement.DTOs.Page;

namespace SportManagement.Services.Interfaces;

public interface IBookingService
{
    Task<BookingDetailDto> CreateAsync(Guid userId, CreateBookingDto request);
    Task<BookingDetailDto?> GetByIdAsync(Guid bookingId, Guid requesterId);
    Task<PagedResultDto<BookingResponseDto>> GetByUserAsync(Guid userId, PaginationParams parameters);
    Task<PagedResultDto<BookingResponseDto>> GetAllAsync(PaginationParams parameters);
    Task<BookingDetailDto> UpdateAsync(Guid bookingId, Guid userId, UpdateBookingDto request);
    Task CancelAsync(Guid bookingId, Guid userId, string? reason);
    Task ConfirmAsync(Guid bookingId);
    Task RejectAsync(Guid bookingId, string reason);
    Task CheckInAsync(Guid bookingId, string checkInCode);
    Task CompleteAsync(Guid bookingId);
    Task<bool> CanCancelAsync(Guid bookingId, Guid userId);
}
