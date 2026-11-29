using SportManagement.DTOs.BookingServices.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    /// <summary>Stores booking extras and reports totals without changing Booking.TotalPrice.</summary>
    public class BookingExtraService : IBookingExtraService
    {
        private readonly IBookingServiceRepository _bookingServiceRepo;
        private readonly IBookingRepository _bookingRepo;
        private readonly IPricingService _pricingService;

        /// <summary>Initializes the booking-extra service with repositories and the pricing authority.</summary>
        public BookingExtraService(
            IBookingServiceRepository bookingServiceRepo,
            IBookingRepository bookingRepo,
            IPricingService pricingService)
        {
            _bookingServiceRepo = bookingServiceRepo;
            _bookingRepo = bookingRepo;
            _pricingService = pricingService;
        }

        /// <summary>Gets a booking's extras in deterministic order, or an empty collection when none exist (Figure 23).</summary>
        /// <remarks>No authorization check is performed; callers such as BookingService must verify access first.</remarks>
        public async Task<IEnumerable<BookingServiceDto>> GetByBookingIdAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId), "Booking");

            var extras = (await _bookingServiceRepo.GetByBookingIdAsync(bookingId)).ToList();
            foreach (var extra in extras)
                ValidateStoredData(extra);

            return extras
                .OrderBy(extra => extra.Service?.ServiceName, StringComparer.Ordinal)
                .ThenBy(extra => extra.ServiceId)
                .ThenBy(extra => extra.Id)
                .Select(extra => new BookingServiceDto
                {
                    Id = extra.Id,
                    BookingId = extra.BookingId,
                    ServiceId = extra.ServiceId,
                    ServiceName = extra.Service?.ServiceName ?? string.Empty,
                    Quantity = extra.Quantity!.Value,
                    Price = extra.Price!.Value
                })
                .ToList();
        }

        /// <summary>Adds an Active service and quantity to a Pending booking using a unit-price snapshot (Figures 21 and 34).</summary>
        /// <remarks>Does not write Booking.TotalPrice; BookingService updates that total after changing extras.</remarks>
        public async Task AddServiceAsync(Guid bookingId, Guid serviceId, int quantity)
        {
            ValidateId(bookingId, nameof(bookingId), "Booking");
            ValidateId(serviceId, nameof(serviceId), "Service");
            if (quantity <= 0)
                throw new ArgumentException("Service quantity must be greater than zero.", nameof(quantity));

            // ASSUMPTION: No maximum quantity or number of services is specified, so no additional limit is enforced.
            var booking = await GetBookingAsync(bookingId);
            EnsurePendingBooking(booking);

            // RULE: Figure 34 — PricingService validates that the selected service exists, is Active, and has a nonnegative price.
            var unitPrice = await _pricingService.CalculateServicePriceAsync(new[] { serviceId });

            var existingExtras = await _bookingServiceRepo.GetByBookingIdAsync(bookingId);
            if (existingExtras.Any(extra => extra.ServiceId == serviceId))
                throw new InvalidOperationException("This service is already part of the booking; use UpdateQuantityAsync to change its quantity.");

            // RULE: Figure 21 — Players may select services and quantities before payment.
            // TEAM-DECISION: no unique index on (BookingId, ServiceId); a concurrent double add could create two rows (totals stay correct because CalculateTotalAsync sums all rows). Consider adding a unique index with a migration later.
            // ASSUMPTION: Callers (BookingService) must call this inside a Serializable transaction; the Pending and duplicate checks are not race-safe on their own.
            await _bookingServiceRepo.AddAsync(new BookingServices
            {
                BookingId = bookingId,
                ServiceId = serviceId,
                Quantity = quantity,
                Price = unitPrice
            });
        }

        /// <summary>Updates an extra's quantity while its booking is Pending, keeping its stored unit price (Figure 21).</summary>
        /// <remarks>Does not write Booking.TotalPrice.</remarks>
        public async Task UpdateQuantityAsync(Guid bookingServiceId, int quantity)
        {
            ValidateId(bookingServiceId, nameof(bookingServiceId), "Booking service");
            if (quantity <= 0)
                throw new ArgumentException("Service quantity must be greater than zero; use RemoveServiceAsync to remove it.", nameof(quantity));

            var extra = await _bookingServiceRepo.GetByIdAsync(bookingServiceId)
                ?? throw new KeyNotFoundException("Booking service not found.");
            var booking = await GetBookingAsync(extra.BookingId);
            EnsurePendingBooking(booking);

            extra.Quantity = quantity;
            await _bookingServiceRepo.UpdateAsync(extra);
        }

        /// <summary>Removes an extra while its booking is Pending (Figure 21).</summary>
        /// <remarks>Does not write Booking.TotalPrice.</remarks>
        public async Task RemoveServiceAsync(Guid bookingServiceId)
        {
            ValidateId(bookingServiceId, nameof(bookingServiceId), "Booking service");

            var extra = await _bookingServiceRepo.GetByIdAsync(bookingServiceId)
                ?? throw new KeyNotFoundException("Booking service not found.");
            var booking = await GetBookingAsync(extra.BookingId);
            EnsurePendingBooking(booking);

            await _bookingServiceRepo.DeleteAsync(bookingServiceId);
        }

        /// <summary>Validates that all requested services exist and are Active (Figures 21 and 34).</summary>
        /// <remarks>Repeated IDs count as additional units in PricingService; an empty collection is valid.</remarks>
        public async Task ValidateServicesAsync(IEnumerable<Guid> serviceIds)
        {
            ArgumentNullException.ThrowIfNull(serviceIds);
            var requestedServiceIds = serviceIds.ToList();
            if (requestedServiceIds.Any(serviceId => serviceId == Guid.Empty))
                throw new ArgumentException("Service IDs must not contain Guid.Empty.", nameof(serviceIds));

            // RULE: Figure 34 — PricingService is the single authority for service activity and price validation.
            _ = await _pricingService.CalculateServicePriceAsync(requestedServiceIds);
        }

        /// <summary>Returns the rounded sum of stored service lines for an existing booking.</summary>
        /// <remarks>Uses stored unit-price snapshots and never writes Booking.TotalPrice.</remarks>
        public async Task<decimal> CalculateTotalAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId), "Booking");
            _ = await GetBookingAsync(bookingId);

            var extras = await _bookingServiceRepo.GetByBookingIdAsync(bookingId);
            return extras.Sum(CalculateLineTotal);
        }

        private async Task<Bookings> GetBookingAsync(Guid bookingId)
        {
            return await _bookingRepo.GetByIdWithBookingSlotsNoTrackingAsync(bookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
        }

        private static void EnsurePendingBooking(Bookings booking)
        {
            // TEAM-DECISION: Extras are editable only while the booking is Pending.
            if (booking.Status != BookingStatus.Pending)
                throw new InvalidOperationException("Booking extras can only be changed while the booking is Pending.");
        }

        private static void ValidateId(Guid id, string parameterName, string entityName)
        {
            if (id == Guid.Empty)
                throw new ArgumentException($"{entityName} ID must not be empty.", parameterName);
        }

        private static void ValidateStoredData(BookingServices extra)
        {
            // TEAM-DECISION: Invalid stored data, including negative prices, is surfaced, not hidden.
            if (!extra.Quantity.HasValue || extra.Quantity.Value <= 0 || !extra.Price.HasValue || extra.Price.Value < 0m)
                throw new InvalidOperationException($"Booking service {extra.Id} has invalid stored quantity or price.");
        }

        // TEAM-DECISION: BookingServices.Price stores the unit-price snapshot; this helper rounds each line total once.
        // TEAM-DECISION: A price change after the service was added can make current-price recomputation differ from the stored snapshot.
        // TEAM-DECISION: If the service was deactivated, current-price validation throws instead of returning a different amount.
        private static decimal CalculateLineTotal(BookingServices extra)
        {
            ValidateStoredData(extra);
            return Math.Round(extra.Price!.Value * extra.Quantity!.Value, 2, MidpointRounding.AwayFromZero);
        }
    }
}
