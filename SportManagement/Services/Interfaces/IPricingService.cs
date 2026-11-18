using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Pricing.Responses;

namespace SportManagement.Services.Interfaces;

public interface IPricingService
{
    Task<BookingPriceDto> CalculateBookingPriceAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, IEnumerable<Guid> serviceIds);
    Task<decimal> CalculateFieldPriceAsync(Guid fieldId, IEnumerable<Guid> slotIds);
    Task<decimal> CalculateServicePriceAsync(IEnumerable<Guid> serviceIds);
    Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(Guid bookingId, Guid recoveryOptionId);
    Task ValidatePriceAsync(Guid bookingId, decimal expectedAmount);
}
