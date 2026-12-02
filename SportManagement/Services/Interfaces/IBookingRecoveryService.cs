using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    /// <summary>Implements Smart Booking Recovery for one affected booking (Figures 5, 22, 27 and 28).</summary>
    public interface IBookingRecoveryService
    {
        /// <summary>Creates a recovery for a future Confirmed booking of the owner's field and generates replacement options.</summary>
        /// <param name="userId">The sport center owner closing the field.</param>
        /// <param name="request">The affected booking, closure reason, and optional description.</param>
        /// <returns>The offers and deadline; Options is empty when no replacement exists and the booking was cancelled and refunded.</returns>
        /// <exception cref="KeyNotFoundException">The booking does not exist.</exception>
        /// <exception cref="InvalidOperationException">The caller is not the owner, the booking is not a future Confirmed booking,
        /// or the booking already has an active recovery.</exception>
        Task<RecoveryOptionResponseDto> CreateRecoveryAsync(
            Guid userId,
            CreateBookingRecoveryDto request);

        /// <summary>Returns the player's open offers that are still bookable.</summary>
        /// <returns>The offers, or null when the recovery does not exist or belongs to another player.</returns>
        /// <exception cref="InvalidOperationException">The offer has expired or is no longer open.</exception>
        Task<RecoveryOptionResponseDto?> GetRecoveryOptionsAsync(
            Guid recoveryId,
            Guid userId,
            RecoverySearchCriteriaDto criteria);

        /// <summary>Swaps the booking to the selected option's field and refunds a cheaper price difference.</summary>
        /// <returns>IsSuccess is false with a message when the option is no longer available; the booking is then unchanged.</returns>
        /// <exception cref="KeyNotFoundException">The recovery or option does not exist.</exception>
        /// <exception cref="InvalidOperationException">The caller is not the booking's player or the offer is no longer open.</exception>
        Task<RecoveryResultDto> AcceptAsync(
            Guid userId,
            AcceptRecoveryDto request);

        /// <summary>Declines every offer, cancels the booking, and refunds the net paid amount.</summary>
        /// <exception cref="KeyNotFoundException">The recovery does not exist.</exception>
        /// <exception cref="InvalidOperationException">The caller is not the booking's player or the offer is no longer open.</exception>
        Task<RecoveryResultDto> RejectAsync(
            Guid userId,
            RejectRecoveryDto request);

        /// <summary>Gets a recovery for the booking's player or the sport center owner.</summary>
        /// <returns>The recovery, or null when it does not exist or the user may not view it.</returns>
        Task<BookingRecoveries?> GetByIdAsync(
            Guid recoveryId,
            Guid userId);

        /// <summary>Expires overdue offers, cancels their bookings, refunds the net paid amount, and notifies players (Figure 28).</summary>
        /// <param name="currentTime">The local time compared with each recovery's ExpiresAt.</param>
        Task ExpireRecoveriesAsync(DateTime currentTime);

        /// <summary>Returns whether the booking has a Pending or OptionsAvailable recovery.</summary>
        Task<bool> HasActiveRecoveryAsync(Guid bookingId);
    }
}
