using SportManagement.DTOs.Bookings.Requests;
using SportManagement.DTOs.Bookings.Responses;
using SportManagement.DTOs.Page;

namespace SportManagement.Services.Interfaces
{
    /// <summary>Creates, reads, updates, and advances booking records.</summary>
    public interface IBookingService
    {
        /// <summary>Creates a Pending booking, its slots, and requested extras.</summary>
        /// <param name="userId">The player creating the booking.</param>
        /// <param name="request">The requested field, date, slots, and extras.</param>
        /// <returns>The created booking details.</returns>
        Task<BookingDetailDto> CreateAsync(Guid userId, CreateBookingDto request);

        /// <summary>Gets booking details when the requester is the player or sport-center owner.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="requesterId">The requesting player's or sport-center owner's identifier.</param>
        /// <returns>The booking details.</returns>
        Task<BookingDetailDto> GetByIdAsync(Guid bookingId, Guid requesterId);

        /// <summary>Gets a user's bookings in pages.</summary>
        /// <param name="userId">The player identifier.</param>
        /// <param name="pagination">The requested page and page size.</param>
        /// <returns>A page of booking responses.</returns>
        Task<PagedResultDto<BookingResponseDto>> GetByUserAsync(Guid userId, PaginationParams pagination);

        /// <summary>Gets all bookings in pages.</summary>
        /// <param name="pagination">The requested page and page size.</param>
        /// <returns>A page of booking responses.</returns>
        Task<PagedResultDto<BookingResponseDto>> GetAllAsync(PaginationParams pagination);

        /// <summary>Updates a Pending booking owned by the player.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="userId">The owning player's identifier.</param>
        /// <param name="request">The requested booking changes.</param>
        /// <returns>The updated booking details.</returns>
        Task<BookingDetailDto> UpdateAsync(Guid bookingId, Guid userId, UpdateBookingDto request);

        /// <summary>Confirms a Pending booking for its sport-center owner.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="ownerId">The sport-center owner's identifier.</param>
        /// <returns>The confirmed booking details.</returns>
        Task<BookingDetailDto> ConfirmAsync(Guid bookingId, Guid ownerId);

        /// <summary>Confirms a Pending booking after a successful payment without checking ownership.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <returns>A task that completes after the booking is confirmed or was already Confirmed.</returns>
        Task ConfirmAfterPaymentAsync(Guid bookingId);

        /// <summary>Completes a Confirmed booking after its last slot has ended.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="ownerId">The sport-center owner's identifier.</param>
        /// <returns>The completed booking details.</returns>
        Task<BookingDetailDto> CompleteAsync(Guid bookingId, Guid ownerId);

        /// <summary>Validates an owner's check-in code, which is valid only while the booking's last slot has NOT yet ended.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="ownerId">The sport-center owner's identifier.</param>
        /// <param name="checkInCode">The submitted check-in code.</param>
        /// <returns>The booking response; no check-in state is persisted.</returns>
        Task<BookingResponseDto> CheckInAsync(Guid bookingId, Guid ownerId, string checkInCode);

        /// <summary>Marks a Confirmed booking as NoShow for its sport-center owner after the first slot has started.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="ownerId">The sport-center owner's identifier.</param>
        /// <returns>The booking details.</returns>
        Task<BookingDetailDto> MarkNoShowAsync(Guid bookingId, Guid ownerId);

        /// <summary>Expires unpaid Pending bookings whose first slot has already started.</summary>
        /// <returns>The number of bookings changed to Expired.</returns>
        Task<int> ExpireUnpaidPendingAsync();

        /// <summary>Cancels a Pending or Confirmed booking for its player and requests any eligible refund.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="userId">The booking player's identifier.</param>
        /// <param name="reason">The cancellation reason.</param>
        /// <returns>The cancelled booking details.</returns>
        Task<BookingDetailDto> CancelAsync(Guid bookingId, Guid userId, string reason);

        /// <summary>Checks whether the player may cancel a booking and returns its cancellation refund quote.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="userId">The booking player's identifier.</param>
        /// <returns>The cancellation eligibility and refund information.</returns>
        Task<BookingCancellationEligibilityDto> CanCancelAsync(Guid bookingId, Guid userId);

        /// <summary>Rejects a Pending booking for its sport-center owner and requests any eligible full refund.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="ownerId">The sport-center owner's identifier.</param>
        /// <param name="reason">The rejection reason.</param>
        /// <returns>The cancelled booking details.</returns>
        Task<BookingDetailDto> RejectAsync(Guid bookingId, Guid ownerId, string reason);

        /// <summary>Cancels a Pending or Confirmed booking for its sport-center owner and requests any eligible full refund.</summary>
        /// <param name="bookingId">The booking identifier.</param>
        /// <param name="ownerId">The sport-center owner's identifier.</param>
        /// <param name="reason">The cancellation reason.</param>
        /// <returns>The cancelled booking details.</returns>
        Task<BookingDetailDto> CancelByOwnerAsync(Guid bookingId, Guid ownerId, string reason);

        // ADDED: Exposes the owner/admin booking list and check-in code lookup already implemented in BookingService.
        /// <summary>Gets a filtered page of bookings of the owner's sport centers.</summary>
        /// <param name="ownerId">The sport-center owner's identifier.</param>
        /// <param name="query">The sport center, field, date, status filters and page.</param>
        /// <returns>A page of owner booking rows.</returns>
        Task<PagedResultDto<OwnerBookingRowDto>> GetByOwnerAsync(Guid ownerId, OwnerBookingQueryDto query);

        /// <summary>Gets a filtered page of bookings of all sport centers.</summary>
        /// <remarks>No admin check is performed; callers must restrict access to admins.</remarks>
        /// <param name="query">The sport center, field, date, status filters and page.</param>
        /// <returns>A page of booking rows.</returns>
        Task<PagedResultDto<OwnerBookingRowDto>> GetForAdminAsync(OwnerBookingQueryDto query);

        /// <summary>Finds a booking of the owner's sport centers by its check-in code.</summary>
        /// <param name="ownerId">The sport-center owner's identifier.</param>
        /// <param name="checkInCode">The check-in code shown by the player.</param>
        /// <returns>The matching booking row.</returns>
        Task<OwnerBookingRowDto> GetByCheckInCodeAsync(Guid ownerId, string checkInCode);
    }
}