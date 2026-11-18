using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Pricing.Responses;
using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class PricingService : IPricingService
{
    private readonly IFieldRepository _fields;
    private readonly ITimeSlotRepository _timeSlots;
    private readonly IServiceRepository _services;
    private readonly IBookingRepository _bookings;
    private readonly IBookingServiceRepository _bookingServices;
    private readonly IRecoveryOptionRepository _recoveryOptions;
    private readonly IClock _clock;

    public PricingService(IFieldRepository fields, ITimeSlotRepository timeSlots, IServiceRepository services, IBookingRepository bookings, IBookingServiceRepository bookingServices, IRecoveryOptionRepository recoveryOptions, IClock clock)
    {
        _fields = fields;
        _timeSlots = timeSlots;
        _services = services;
        _bookings = bookings;
        _bookingServices = bookingServices;
        _recoveryOptions = recoveryOptions;
        _clock = clock;
    }

    // Implements Figure 21: calculate and display the estimated booking price.
    public async Task<BookingPriceDto> CalculateBookingPriceAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, IEnumerable<Guid> serviceIds)
    {
        var fieldPrice = await CalculateFieldPriceAsync(fieldId, slotIds);
        var servicePrice = await CalculateServicePriceAsync(serviceIds);
        return new BookingPriceDto { SlotPrice = (double)fieldPrice, ServicePrice = (double)servicePrice, TotalPrice = (double)(fieldPrice + servicePrice) };
    }

    // Implements Figure 21: calculate the field component from each selected slot.
    public async Task<decimal> CalculateFieldPriceAsync(Guid fieldId, IEnumerable<Guid> slotIds)
    {
        var field = await _fields.GetByIdAsync(fieldId) ?? throw new ServiceNotFoundException("Field was not found.");
        if (field.Status != FieldStatus.Active || field.SportCenter?.Status != SportCenterStatus.Active) throw new ServiceValidationException("The field is not active.");
        var ids = slotIds?.Distinct().ToList() ?? new List<Guid>();
        if (ids.Count == 0) throw new ServiceValidationException("At least one time slot is required.");
        var all = (await _timeSlots.GetAllAsync()).Select(x => x.Id).ToHashSet();
        if (ids.Any(id => !all.Contains(id))) throw new ServiceValidationException("A selected time slot was not found.");
        return (decimal)field.PricePerSlot * ids.Count;
    }

    // Implements Figure 21: calculate active service unit prices.
    public async Task<decimal> CalculateServicePriceAsync(IEnumerable<Guid> serviceIds)
    {
        decimal total = 0;
        foreach (var id in serviceIds ?? Enumerable.Empty<Guid>())
        {
            var service = await _services.GetByIdAsync(id) ?? throw new ServiceNotFoundException("Service was not found.");
            if (service.Status != ServiceStatus.Active) throw new ServiceValidationException("Only active services can be priced.");
            total += (decimal)service.Price;
        }
        return total;
    }

    // Implements Figure 27: calculate replacement price minus original booking price.
    public async Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(Guid bookingId, Guid recoveryOptionId)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        var option = await _recoveryOptions.GetByIdAsync(recoveryOptionId) ?? throw new ServiceNotFoundException("Recovery option was not found.");
        if (option.RecoveryId == Guid.Empty || option.Status != RecoveryOptionStatus.Available || option.Recovery?.Status != BookingRecoveryStatus.OptionsAvailable || (option.Recovery.ExpiresAt.HasValue && option.Recovery.ExpiresAt.Value <= _clock.UtcNow))
            throw new ServiceValidationException("The recovery option is unavailable or expired.");
        var original = (decimal)booking.TotalPrice;
        var difference = (decimal)option.Price - original;
        var adjustment = difference > 0 ? RecoveryAdjustmentType.AdditionalPayment : difference < 0 ? RecoveryAdjustmentType.Refund : RecoveryAdjustmentType.None;
        return new RecoveryPriceDifferenceDto { OriginalPrice = original, NewPrice = (decimal)option.Price, Difference = difference, AdjustmentType = adjustment };
    }

    // Implements Figure 21: recalculate current booking price before payment.
    public async Task ValidatePriceAsync(Guid bookingId, decimal expectedAmount)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        var slotIds = booking.BookingSlots.Select(x => x.SlotId).ToList();
        var fieldPrice = await CalculateFieldPriceAsync(booking.FieldId, slotIds);
        var serviceRows = await _bookingServices.GetByBookingIdAsync(bookingId);
        var current = fieldPrice + serviceRows.Sum(x => (decimal)x.Price * x.Quantity);
        if (Math.Abs(current - expectedAmount) > 0.01m) throw new ServiceValidationException("The booking price has changed.");
    }
}
