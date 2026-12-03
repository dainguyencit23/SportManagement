using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Pricing.Responses;

namespace SportManagement.Services.Interfaces
{
    /// <summary>Calculates server-side prices using decimal amounts rounded to two places, away from zero.</summary>
    public interface IPricingService
    {
        /// <summary>Calculates field and active-service totals for a booking estimate (Figures 20 and 21).</summary>
        /// <param name="fieldId">The field to price.</param>
        /// <param name="bookingDate">The requested date; current models contain no date-based price.</param>
        /// <param name="slotIds">Distinct, existing slots; each slot is priced once.</param>
        /// <param name="serviceIds">Active service IDs; repeated IDs each represent one unit.</param>
        /// <returns>The field/service breakdown and rounded total.</returns>
        /// <exception cref="ArgumentException">An input collection is null, slots are empty, or IDs are invalid.</exception>
        /// <exception cref="KeyNotFoundException">The field, a slot, or a service does not exist.</exception>
        /// <exception cref="InvalidOperationException">PricePerSlot is null or negative, or a service is inactive or has a negative price.</exception>
        Task<BookingPriceDto> CalculateBookingPriceAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, IEnumerable<Guid> serviceIds);

        /// <summary>Calculates a booking estimate using explicit service quantities (Figures 20 and 21).</summary>
        /// <param name="fieldId">The field to price.</param>
        /// <param name="bookingDate">The requested date; current models contain no date-based price.</param>
        /// <param name="slotIds">Distinct, existing slots; each slot is priced once.</param>
        /// <param name="services">Distinct active service IDs with positive quantities.</param>
        /// <returns>The field/service breakdown and rounded total.</returns>
        /// <exception cref="ArgumentException">An input collection is null, slots are empty, or an ID/quantity is invalid.</exception>
        /// <exception cref="KeyNotFoundException">The field, a slot, or a service does not exist.</exception>
        /// <exception cref="InvalidOperationException">PricePerSlot is null or negative, or a service is inactive or has a negative price.</exception>
        Task<BookingPriceDto> CalculateBookingPriceAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, IEnumerable<(Guid ServiceId, int Quantity)> services);

        /// <summary>Calculates field price as PricePerSlot multiplied by selected-slot count (Figures 20 and 21).</summary>
        /// <param name="fieldId">The field to price.</param>
        /// <param name="slotIds">Distinct, existing slot IDs; the collection must not be empty.</param>
        /// <returns>The rounded field price.</returns>
        /// <exception cref="ArgumentException">The slot collection is null, empty, duplicated, or contains Guid.Empty.</exception>
        /// <exception cref="KeyNotFoundException">The field or a slot does not exist.</exception>
        /// <exception cref="InvalidOperationException">The field's PricePerSlot is null.</exception>
        Task<decimal> CalculateFieldPriceAsync(Guid fieldId, IEnumerable<Guid> slotIds);

        /// <summary>Calculates current prices for active services; repeated IDs count as additional units (Figures 21 and 34).</summary>
        /// <param name="serviceIds">Service IDs; an empty collection means no extras, and repeated IDs each count as one unit.</param>
        /// <returns>The rounded service total.</returns>
        /// <exception cref="ArgumentException">The collection is null or contains Guid.Empty.</exception>
        /// <exception cref="KeyNotFoundException">A service does not exist.</exception>
        /// <exception cref="InvalidOperationException">A service is inactive or its price is negative.</exception>
        Task<decimal> CalculateServicePriceAsync(IEnumerable<Guid> serviceIds);

        /// <summary>Calculates current prices for active services with explicit quantities (Figures 21 and 34).</summary>
        /// <param name="services">Distinct service IDs with positive quantities; an empty collection means no extras.</param>
        /// <returns>The rounded service total.</returns>
        /// <exception cref="ArgumentException">The collection is null or has an empty ID, nonpositive quantity, or duplicate ID.</exception>
        /// <exception cref="KeyNotFoundException">A service does not exist.</exception>
        /// <exception cref="InvalidOperationException">A service is inactive or its price is negative.</exception>
        Task<decimal> CalculateServicePriceAsync(IEnumerable<(Guid ServiceId, int Quantity)> services);

        /// <summary>Calculates a signed replacement-field price difference: new minus original (Figures 27 and 25).</summary>
        /// <param name="bookingId">The affected booking.</param>
        /// <param name="recoveryOptionId">An option belonging to the booking's recovery.</param>
        /// <returns>Positive means additional payment, negative means refund of the difference, and zero means no adjustment.</returns>
        /// <exception cref="KeyNotFoundException">The booking, option, field, or slot does not exist.</exception>
        /// <exception cref="InvalidOperationException">The option does not belong to the booking's recovery or field pricing is invalid.</exception>
        Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(Guid bookingId, Guid recoveryOptionId);
        Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(
            Guid originalFieldId, Guid replacementFieldId, IEnumerable<Guid> slotIds);

        /// <summary>Revalidates a Pending booking using current prices or compares other statuses to stored total (Figure 21).</summary>
        /// <param name="bookingId">The booking to validate.</param>
        /// <param name="expectedAmount">The amount supplied for comparison.</param>
        /// <exception cref="KeyNotFoundException">The booking does not exist.</exception>
        /// <exception cref="InvalidOperationException">Stored pricing data is invalid or the rounded amounts do not match.</exception>
        Task ValidatePriceAsync(Guid bookingId, decimal expectedAmount);
    }
}
