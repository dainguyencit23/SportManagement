using System.Globalization;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Pricing.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    // Pricing entry points: CalculateBookingPriceAsync, CalculateFieldPriceAsync, CalculateServicePriceAsync,
    // CalculateRecoveryDifferenceAsync, and ValidatePriceAsync.
    // CalculateFieldPriceCoreAsync is shared by booking/recovery; CalculateServicePriceCoreAsync is shared by all service-price overloads.
    // ASSUMPTION: PricePerSlot applies once per selected slot; no slot- or date-specific pricing data exists.
    // ASSUMPTION: An empty service list means no extras and costs zero (Figure 21).
    public class PricingService : IPricingService
    {
        private readonly IFieldRepository _fieldRepo;
        private readonly ITimeSlotRepository _timeSlotRepo;
        private readonly IServiceRepository _serviceRepo;
        private readonly IBookingRepository _bookingRepo;
        private readonly IBookingServiceRepository _bookingServiceRepo;
        private readonly IBookingRecoveryRepository _bookingRecoveryRepo;

        public PricingService(
            IFieldRepository fieldRepo,
            ITimeSlotRepository timeSlotRepo,
            IServiceRepository serviceRepo,
            IBookingRepository bookingRepo,
            IBookingServiceRepository bookingServiceRepo,
            IBookingRecoveryRepository bookingRecoveryRepo)
        {
            _fieldRepo = fieldRepo;
            _timeSlotRepo = timeSlotRepo;
            _serviceRepo = serviceRepo;
            _bookingRepo = bookingRepo;
            _bookingServiceRepo = bookingServiceRepo;
            _bookingRecoveryRepo = bookingRecoveryRepo;
        }

        /// <summary>Calculates a server-side field/service estimate before payment (Figures 20 and 21).</summary>
        /// <param name="fieldId">The field to price.</param>
        /// <param name="bookingDate">The requested date; no date-based rate exists in the current model.</param>
        /// <param name="slotIds">Distinct, existing slots; each slot is priced once.</param>
        /// <param name="serviceIds">Active service IDs; repeated IDs count as additional units.</param>
        /// <returns>The rounded field/service breakdown and total.</returns>
        /// <exception cref="ArgumentException">A required input is null/empty or contains duplicate or empty IDs.</exception>
        /// <exception cref="KeyNotFoundException">The field, a slot, or a service does not exist.</exception>
        /// <exception cref="InvalidOperationException">A field price is null or a service is inactive/has a negative price.</exception>
        public async Task<BookingPriceDto> CalculateBookingPriceAsync(
            Guid fieldId,
            DateTime bookingDate,
            IEnumerable<Guid> slotIds,
            IEnumerable<Guid> serviceIds)
        {
            if (fieldId == Guid.Empty)
                throw new ArgumentException("Field ID must not be empty.", nameof(fieldId));

            var requestedSlotIds = NormalizeSlotIds(slotIds);
            var serviceQuantities = NormalizeRepeatedServiceIds(serviceIds);
            return await CalculateBookingPriceCoreAsync(fieldId, bookingDate, requestedSlotIds, serviceQuantities);
        }

        /// <summary>Calculates a server-side estimate using explicit active-service quantities (Figures 20 and 21).</summary>
        /// <param name="fieldId">The field to price.</param>
        /// <param name="bookingDate">The requested date; no date-based rate exists in the current model.</param>
        /// <param name="slotIds">Distinct, existing slots; each slot is priced once.</param>
        /// <param name="services">Distinct active service IDs with positive quantities.</param>
        /// <returns>The rounded field/service breakdown and total.</returns>
        /// <exception cref="ArgumentException">A required input is null/empty or an ID/quantity is invalid.</exception>
        /// <exception cref="KeyNotFoundException">The field, a slot, or a service does not exist.</exception>
        /// <exception cref="InvalidOperationException">A field price is null or a service is inactive/has a negative price.</exception>
        public async Task<BookingPriceDto> CalculateBookingPriceAsync(
            Guid fieldId,
            DateTime bookingDate,
            IEnumerable<Guid> slotIds,
            IEnumerable<(Guid ServiceId, int Quantity)> services)
        {
            if (fieldId == Guid.Empty)
                throw new ArgumentException("Field ID must not be empty.", nameof(fieldId));

            var requestedSlotIds = NormalizeSlotIds(slotIds);
            var serviceQuantities = NormalizeServiceQuantities(services);
            return await CalculateBookingPriceCoreAsync(fieldId, bookingDate, requestedSlotIds, serviceQuantities);
        }

        /// <summary>Calculates field price as PricePerSlot multiplied by the number of selected slots (Figures 20 and 21).</summary>
        /// <param name="fieldId">The field to price.</param>
        /// <param name="slotIds">Distinct, existing slot IDs; the collection must not be empty.</param>
        /// <returns>The rounded field price.</returns>
        /// <exception cref="ArgumentException">The slot collection is null, empty, duplicated, or contains Guid.Empty.</exception>
        /// <exception cref="KeyNotFoundException">The field or a slot does not exist.</exception>
        /// <exception cref="InvalidOperationException">The field's PricePerSlot is null.</exception>
        public async Task<decimal> CalculateFieldPriceAsync(Guid fieldId, IEnumerable<Guid> slotIds)
        {
            if (fieldId == Guid.Empty)
                throw new ArgumentException("Field ID must not be empty.", nameof(fieldId));

            var requestedSlotIds = NormalizeSlotIds(slotIds);
            var fieldPrice = await CalculateFieldPriceCoreAsync(fieldId, requestedSlotIds);
            return fieldPrice.TotalPrice;
        }

        /// <summary>Calculates current prices for active services; repeated IDs count as additional units (Figures 21 and 34).</summary>
        /// <param name="serviceIds">Service IDs; an empty collection means no extras, and repeated IDs each count as one unit.</param>
        /// <returns>The rounded service total.</returns>
        /// <exception cref="ArgumentException">The collection is null or contains Guid.Empty.</exception>
        /// <exception cref="KeyNotFoundException">A service does not exist.</exception>
        /// <exception cref="InvalidOperationException">A service is inactive or its price is negative.</exception>
        public async Task<decimal> CalculateServicePriceAsync(IEnumerable<Guid> serviceIds)
        {
            var serviceQuantities = NormalizeRepeatedServiceIds(serviceIds);
            var pricing = await CalculateServicePriceCoreAsync(serviceQuantities);
            return pricing.TotalPrice;
        }

        /// <summary>Calculates current prices for active services with explicit quantities (Figures 21 and 34).</summary>
        /// <param name="services">Distinct service IDs with positive quantities; an empty collection means no extras.</param>
        /// <returns>The rounded service total.</returns>
        /// <exception cref="ArgumentException">The collection is null or has an empty ID, nonpositive quantity, or duplicate ID.</exception>
        /// <exception cref="KeyNotFoundException">A service does not exist.</exception>
        /// <exception cref="InvalidOperationException">A service is inactive or its price is negative.</exception>
        public async Task<decimal> CalculateServicePriceAsync(IEnumerable<(Guid ServiceId, int Quantity)> services)
        {
            var serviceQuantities = NormalizeServiceQuantities(services);
            var pricing = await CalculateServicePriceCoreAsync(serviceQuantities);
            return pricing.TotalPrice;
        }

        /// <summary>Calculates the signed replacement-minus-original field price difference (Figures 27 and 25).</summary>
        /// <param name="bookingId">The affected booking.</param>
        /// <param name="recoveryOptionId">An option belonging to the booking's recovery.</param>
        /// <returns>Positive means additional payment, negative means refund of the difference, and zero means no adjustment.</returns>
        /// <exception cref="KeyNotFoundException">The booking, option, field, or slot does not exist.</exception>
        /// <exception cref="InvalidOperationException">The option does not belong to this booking's recovery or field pricing is invalid.</exception>
        public Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(Guid bookingId, Guid recoveryOptionId)
        {
            if (bookingId == Guid.Empty)
                throw new ArgumentException("Booking ID must not be empty.", nameof(bookingId));
            if (recoveryOptionId == Guid.Empty)
                throw new ArgumentException("Recovery option ID must not be empty.", nameof(recoveryOptionId));

            return CalculateRecoveryDifferenceCore(bookingId, recoveryOptionId);
        }

        /// <summary>Validates an expected amount using current Pending prices or the stored total for other statuses (Figure 21).</summary>
        /// <param name="bookingId">The booking to validate.</param>
        /// <param name="expectedAmount">The amount supplied for comparison.</param>
        /// <exception cref="KeyNotFoundException">The booking, field, slot, or service does not exist.</exception>
        /// <exception cref="InvalidOperationException">Booking pricing data is invalid or the rounded amounts do not match.</exception>
        public async Task ValidatePriceAsync(Guid bookingId, decimal expectedAmount)
        {
            if (bookingId == Guid.Empty)
                throw new ArgumentException("Booking ID must not be empty.", nameof(bookingId));

            var booking = await _bookingRepo.GetByIdWithBookingSlotsNoTrackingAsync(bookingId)
                ?? throw new KeyNotFoundException("Booking not found.");

            decimal actualAmount;
            if (booking.Status == BookingStatus.Pending)
            {
                // RULE: Revalidate with current server prices before payment (Figure 21).
                var slotIds = booking.BookingSlots.Select(slot => slot.SlotId).ToList();
                if (slotIds.Count == 0)
                    throw new InvalidOperationException("The Pending booking has no slots to price.");

                var fieldPrice = await CalculateFieldPriceCoreAsync(booking.FieldId, slotIds);
                var bookingServices = await _bookingServiceRepo.GetByBookingIdAsync(bookingId);
                // TEAM-DECISION: define whether BookingServices.Price is a unit-price snapshot or a line total.
                var serviceQuantities = GetBookingServiceQuantities(bookingServices);
                var servicePricing = await CalculateServicePriceCoreAsync(serviceQuantities);
                actualAmount = RoundMoney(fieldPrice.TotalPrice + servicePricing.TotalPrice);

                // TEAM-DECISION: Pending comparison uses rounded current field and active service prices, not stored BookingServices.Price snapshots.
            }
            else
            {
                // TEAM-DECISION: Non-Pending bookings use stored TotalPrice because current rates can change after payment (Figure 21).
                if (!booking.TotalPrice.HasValue)
                    throw new InvalidOperationException("The booking has no stored total price to validate.");

                actualAmount = RoundMoney(booking.TotalPrice.Value);
            }

            var roundedExpectedAmount = RoundMoney(expectedAmount);
            if (roundedExpectedAmount != actualAmount)
            {
                throw new InvalidOperationException(
                    $"Price mismatch. Expected {FormatPrice(roundedExpectedAmount)}; actual {FormatPrice(actualAmount)}.");
            }
        }

        private async Task<BookingPriceDto> CalculateBookingPriceCoreAsync(
            Guid fieldId,
            DateTime bookingDate,
            IReadOnlyList<Guid> slotIds,
            IReadOnlyList<(Guid ServiceId, int Quantity)> serviceQuantities)
        {
            // RULE: Prices are calculated on the server for the estimate and recalculated before payment (Figure 21).
            // ASSUMPTION: bookingDate does not affect price because no date-based pricing property exists (Figures 20–21).
            _ = bookingDate;

            var fieldPricing = await CalculateFieldPriceCoreAsync(fieldId, slotIds);
            var servicePricing = await CalculateServicePriceCoreAsync(serviceQuantities);
            var totalPrice = fieldPricing.TotalPrice + servicePricing.TotalPrice;
            var details = new List<BookingPriceDetailDto>
            {
                new()
                {
                    Description = fieldPricing.FieldName,
                    Quantity = fieldPricing.Quantity,
                    UnitPrice = fieldPricing.UnitPrice,
                    TotalPrice = fieldPricing.TotalPrice
                }
            };
            details.AddRange(servicePricing.Details);

            return new BookingPriceDto
            {
                SlotPrice = fieldPricing.TotalPrice,
                ServicePrice = servicePricing.TotalPrice,
                TotalPrice = totalPrice,
                Details = details
            };
        }

        private async Task<FieldPricingResult> CalculateFieldPriceCoreAsync(Guid fieldId, IReadOnlyList<Guid> slotIds)
        {
            // TEAM-DECISION: PricePerSlot is nullable; null is invalid pricing data, never a zero price.
            var field = await _fieldRepo.GetByIdWithCenterNoTrackingAsync(fieldId)
                ?? throw new KeyNotFoundException("Field not found.");

            var existingSlots = (await _timeSlotRepo.GetByIdsAsync(slotIds)).Select(slot => slot.Id).ToHashSet();
            var missingSlotIds = slotIds.Where(slotId => !existingSlots.Contains(slotId)).ToList();
            if (missingSlotIds.Count > 0)
                throw new KeyNotFoundException($"Time slots not found: {FormatIds(missingSlotIds)}.");

            if (!field.PricePerSlot.HasValue)
                throw new InvalidOperationException("The field has no PricePerSlot configured.");
            // TEAM-DECISION: negative PricePerSlot is invalid pricing data, same as null.
            if (field.PricePerSlot.Value < 0m)
                throw new InvalidOperationException("The field PricePerSlot cannot be negative.");

            // ASSUMPTION: PricePerSlot applies once per selected slot; no slot-specific rate exists (Figures 20–21).
            var unitPrice = field.PricePerSlot.Value;
            var totalPrice = RoundMoney(unitPrice * slotIds.Count);
            return new FieldPricingResult(field.FieldName, slotIds.Count, unitPrice, totalPrice);
        }

        private async Task<ServicePricingResult> CalculateServicePriceCoreAsync(
            IReadOnlyList<(Guid ServiceId, int Quantity)> serviceQuantities)
        {
            if (serviceQuantities.Count == 0)
                return new ServicePricingResult(0m, new List<BookingPriceDetailDto>());

            var serviceIds = serviceQuantities.Select(item => item.ServiceId).ToList();
            var services = (await _serviceRepo.GetByIdsAsync(serviceIds)).ToDictionary(service => service.Id);
            var missingServiceIds = serviceIds.Where(id => !services.ContainsKey(id)).ToList();
            if (missingServiceIds.Count > 0)
                throw new KeyNotFoundException($"Services not found: {FormatIds(missingServiceIds)}.");

            var inactiveServiceIds = serviceQuantities
                .Where(item => services[item.ServiceId].Status != ServiceStatus.Active)
                .Select(item => item.ServiceId)
                .ToList();
            if (inactiveServiceIds.Count > 0)
                throw new InvalidOperationException($"Only Active services can be priced: {FormatIds(inactiveServiceIds)}.");

            var negativePriceIds = serviceQuantities
                .Where(item => services[item.ServiceId].Price < 0m)
                .Select(item => item.ServiceId)
                .ToList();
            if (negativePriceIds.Count > 0)
                throw new InvalidOperationException($"Service prices cannot be negative: {FormatIds(negativePriceIds)}.");

            // RULE: Only Active services are priced; used services may become Inactive (Figure 34).
            var details = serviceQuantities.Select(item =>
            {
                var service = services[item.ServiceId];
                return new BookingPriceDetailDto
                {
                    Description = service.ServiceName,
                    Quantity = item.Quantity,
                    UnitPrice = service.Price,
                    TotalPrice = RoundMoney(service.Price * item.Quantity)
                };
            }).ToList();

            return new ServicePricingResult(details.Sum(detail => detail.TotalPrice), details);
        }

        // TEAM-DECISION: Option A (field price only, current prices) original = old field PricePerSlot x slot count; replacement = new field PricePerSlot x same slot count; difference = replacement - original.
        // RULE: Difference > 0 means additional payment, < 0 means refund of the difference only, and = 0 means none (Figures 27 and 25).
        // ASSUMPTION: Example only: 2 slots x 200,000 old versus 2 slots x 250,000 new gives +100,000.
        // TEAM-DECISION: Weakness: original price uses the old field's CURRENT price, not the amount paid, so it may differ after a price change.
        // TEAM-DECISION: Option B compares stored Booking.TotalPrice with replacement field price plus services; it requires BookingServices.Price semantics.
        // TEAM-DECISION: Option C trusts the recovery option's stored price snapshot.
        private async Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceCore(Guid bookingId, Guid recoveryOptionId)
        {
            var booking = await _bookingRepo.GetByIdWithBookingSlotsNoTrackingAsync(bookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            var option = await _bookingRecoveryRepo.GetOptionByIdNoTrackingAsync(recoveryOptionId)
                ?? throw new KeyNotFoundException("Recovery option not found.");

            if (option.Recovery?.BookingId != booking.Id)
                throw new InvalidOperationException("The recovery option does not belong to this booking.");

            var slotIds = booking.BookingSlots.Select(slot => slot.SlotId).ToList();
            if (slotIds.Count == 0)
                throw new InvalidOperationException("The booking has no slots to price for recovery.");

            // TEAM-DECISION: Services are excluded because Figure 27 swaps the field and retains the booking's slots; Option B can include unchanged services.
            // TEAM-DECISION: Earlier recovery charges and partial refunds are ignored; Figure 25 defines refund flows but not their effect on a later recovery difference.
            // TEAM-DECISION: RecoveryOptions.Price and PriceDifference are recomputed, not trusted; Option C can trust a defined stored snapshot (Figure 27).
            // TEAM-DECISION: Only option ownership is checked; status, expiry, and replacement-field availability remain the recovery flow's responsibility (Figure 27).
            var originalPrice = await CalculateFieldPriceCoreAsync(booking.FieldId, slotIds);
            var replacementPrice = await CalculateFieldPriceCoreAsync(option.FieldId, slotIds);
            var difference = RoundMoney(replacementPrice.TotalPrice - originalPrice.TotalPrice);

            var adjustmentType = difference switch
            {
                > 0m => RecoveryAdjustmentType.AdditionalPayment,
                < 0m => RecoveryAdjustmentType.Refund,
                _ => RecoveryAdjustmentType.None
            };

            return new RecoveryPriceDifferenceDto
            {
                OriginalPrice = originalPrice.TotalPrice,
                NewPrice = replacementPrice.TotalPrice,
                Difference = difference,
                AdjustmentType = adjustmentType
            };
        }

        private static List<Guid> NormalizeSlotIds(IEnumerable<Guid> slotIds)
        {
            ArgumentNullException.ThrowIfNull(slotIds);
            var ids = slotIds.ToList();
            if (ids.Count == 0)
                throw new ArgumentException("At least one slot must be provided.", nameof(slotIds));
            if (ids.Any(id => id == Guid.Empty))
                throw new ArgumentException("Slot IDs must not contain Guid.Empty.", nameof(slotIds));
            if (ids.Distinct().Count() != ids.Count)
                throw new ArgumentException("Slot IDs must not contain duplicates.", nameof(slotIds));
            return ids;
        }

        private static List<(Guid ServiceId, int Quantity)> NormalizeRepeatedServiceIds(IEnumerable<Guid> serviceIds)
        {
            ArgumentNullException.ThrowIfNull(serviceIds);
            var ids = serviceIds.ToList();
            if (ids.Any(id => id == Guid.Empty))
                throw new ArgumentException("Service IDs must not contain Guid.Empty.", nameof(serviceIds));

            // ASSUMPTION: Repeated IDs represent one unit each because the legacy API has no quantity parameter (Figure 21).
            return ids.GroupBy(id => id)
                .Select(group => (ServiceId: group.Key, Quantity: group.Count()))
                .ToList();
        }

        private static List<(Guid ServiceId, int Quantity)> NormalizeServiceQuantities(
            IEnumerable<(Guid ServiceId, int Quantity)> services)
        {
            ArgumentNullException.ThrowIfNull(services);
            var items = services.ToList();
            if (items.Any(item => item.ServiceId == Guid.Empty))
                throw new ArgumentException("Service IDs must not contain Guid.Empty.", nameof(services));
            if (items.Any(item => item.Quantity <= 0))
                throw new ArgumentException("Service quantities must be positive.", nameof(services));
            if (items.Select(item => item.ServiceId).Distinct().Count() != items.Count)
                throw new ArgumentException("Service IDs must not contain duplicates in the quantity list.", nameof(services));
            return items;
        }

        private static List<(Guid ServiceId, int Quantity)> GetBookingServiceQuantities(IEnumerable<BookingServices> bookingServices)
        {
            var items = bookingServices.ToList();
            if (items.Any(item => !item.Quantity.HasValue || item.Quantity.Value <= 0))
                throw new InvalidOperationException("Booking service quantities must be positive.");

            return items.GroupBy(item => item.ServiceId)
                .Select(group => (ServiceId: group.Key, Quantity: group.Sum(item => item.Quantity!.Value)))
                .ToList();
        }

        /// <summary>Applies the single monetary rounding rule used by all pricing calculations and comparisons.</summary>
        // RULE: Unit prices stay unrounded; each line total is rounded once; totals are sums of rounded lines.
        private static decimal RoundMoney(decimal amount)
        {
            return Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        }

        private static string FormatIds(IEnumerable<Guid> ids)
        {
            return string.Join(", ", ids);
        }

        private static string FormatPrice(decimal amount)
        {
            return amount.ToString("F2", CultureInfo.InvariantCulture);
        }

        private sealed record FieldPricingResult(string FieldName, int Quantity, decimal UnitPrice, decimal TotalPrice);

        private sealed record ServicePricingResult(decimal TotalPrice, List<BookingPriceDetailDto> Details);
    }
}
