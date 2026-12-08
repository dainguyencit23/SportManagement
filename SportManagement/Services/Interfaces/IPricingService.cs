using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Pricing.Responses;
namespace SportManagement.Services.Interfaces
{
    public interface IPricingService
    {
        Task<BookingPriceDto> CalculateBookingPriceAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, IEnumerable<Guid> serviceIds);
        Task<BookingPriceDto> CalculateBookingPriceAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, IEnumerable<(Guid ServiceId, int Quantity)> services);
        Task<decimal> CalculateFieldPriceAsync(Guid fieldId, IEnumerable<Guid> slotIds);
        Task<decimal> CalculateServicePriceAsync(IEnumerable<Guid> serviceIds);
        Task<decimal> CalculateServicePriceAsync(IEnumerable<(Guid ServiceId, int Quantity)> services);
        Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(Guid bookingId, Guid recoveryOptionId);
        Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(Guid originalFieldId, Guid replacementFieldId, IEnumerable<Guid> slotIds);
        Task ValidatePriceAsync(Guid bookingId, decimal expectedAmount);
    }
}
