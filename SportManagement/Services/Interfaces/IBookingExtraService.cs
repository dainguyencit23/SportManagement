using SportManagement.DTOs.BookingServices.Responses;

namespace SportManagement.Services.Interfaces
{
    public interface IBookingExtraService
    {
        /// <summary>Gets a booking's extras in deterministic order (Figure 23).</summary>
        /// <remarks>No authorization check is performed; callers must verify access first.</remarks>
        Task<IEnumerable<BookingServiceDto>> GetByBookingIdAsync(Guid bookingId);

        /// <summary>Adds an Active service with its requested quantity to a Pending booking (Figures 21 and 34).</summary>
        /// <remarks>
        /// Callers (BookingService) must call this inside a Serializable transaction; the Pending and duplicate checks are not race-safe on their own.
        /// Stores the unit-price snapshot returned by IPricingService; does not write Booking.TotalPrice.
        /// </remarks>
        Task AddServiceAsync(Guid bookingId, Guid serviceId, int quantity);

        /// <summary>Changes an extra's quantity while its booking is Pending (Figure 21).</summary>
        /// <remarks>Keeps the stored unit-price snapshot and does not write Booking.TotalPrice.</remarks>
        Task UpdateQuantityAsync(Guid bookingServiceId, int quantity);

        /// <summary>Removes an extra while its booking is Pending (Figure 21).</summary>
        /// <remarks>Does not write Booking.TotalPrice.</remarks>
        Task RemoveServiceAsync(Guid bookingServiceId);

        /// <summary>Validates that all requested service IDs exist and are Active (Figures 21 and 34).</summary>
        /// <remarks>Repeated IDs are passed to PricingService as additional units; an empty collection is valid.</remarks>
        Task ValidateServicesAsync(IEnumerable<Guid> serviceIds);

        /// <summary>Returns the rounded sum of stored extra-service lines for an existing booking.</summary>
        /// <remarks>Uses stored unit-price snapshots and never writes Booking.TotalPrice.</remarks>
        Task<decimal> CalculateTotalAsync(Guid bookingId);
    }
}
