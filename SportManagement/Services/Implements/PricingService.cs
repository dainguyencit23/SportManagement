using System.Globalization;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Pricing.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class PricingService : IPricingService
    {
        private readonly IFieldRepository _fieldRepo;
        private readonly ITimeSlotRepository _timeSlotRepo;
        private readonly IServiceRepository _serviceRepo;
        private readonly IBookingRepository _bookingRepo;
        private readonly IBookingServiceRepository _bookingServiceRepo;
        private readonly IBookingRecoveryRepository _bookingRecoveryRepo;
        public PricingService(IFieldRepository fieldRepo, ITimeSlotRepository timeSlotRepo, IServiceRepository serviceRepo, IBookingRepository bookingRepo, IBookingServiceRepository bookingServiceRepo, IBookingRecoveryRepository bookingRecoveryRepo)
        {
            _fieldRepo = fieldRepo;
            _timeSlotRepo = timeSlotRepo;
            _serviceRepo = serviceRepo;
            _bookingRepo = bookingRepo;
            _bookingServiceRepo = bookingServiceRepo;
            _bookingRecoveryRepo = bookingRecoveryRepo;
        }

        public async Task<BookingPriceDto> CalculateBookingPriceAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, IEnumerable<Guid> serviceIds)
        {
            if (fieldId == Guid.Empty)
                throw new ArgumentException("Field id must not be empty", nameof(fieldId));
            var requestedSlotIds = NormalizeSlotIds(slotIds);
            var serviceQuantities = NormalizeRepeatedServiceIds(serviceIds);
            return await CalculateBookingPriceCoreAsync(fieldId, bookingDate, requestedSlotIds, serviceQuantities);
        }

        public async Task<BookingPriceDto> CalculateBookingPriceAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, IEnumerable<(Guid ServiceId, int Quantity)> services)
        {
            if (fieldId == Guid.Empty)
                throw new ArgumentException("Field id must not be empty", nameof(fieldId));
            var requestedSlotIds = NormalizeSlotIds(slotIds);
            var serviceQuantities = NormalizeServiceQuantities(services);
            return await CalculateBookingPriceCoreAsync(fieldId, bookingDate, requestedSlotIds, serviceQuantities);
        }

        public async Task<decimal> CalculateFieldPriceAsync(Guid fieldId, IEnumerable<Guid> slotIds)
        {
            if (fieldId == Guid.Empty) throw new ArgumentException("Field id must not be empty", nameof(fieldId));
            var requestedSlotIds = NormalizeSlotIds(slotIds);
            var fieldPrice = await CalculateFieldPriceCoreAsync(fieldId, requestedSlotIds);
            return fieldPrice.TotalPrice;
        }

        public async Task<decimal> CalculateServicePriceAsync(IEnumerable<Guid> serviceIds)
        {
            var serviceQuantities = NormalizeRepeatedServiceIds(serviceIds);
            var pricing = await CalculateServicePriceCoreAsync(serviceQuantities);
            return pricing.TotalPrice;
        }

        public async Task<decimal> CalculateServicePriceAsync(IEnumerable<(Guid ServiceId, int Quantity)> services)
        {
            var serviceQuantities = NormalizeServiceQuantities(services);
            var pricing = await CalculateServicePriceCoreAsync(serviceQuantities);
            return pricing.TotalPrice;
        }

        public async Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(Guid bookingId, Guid recoveryOptionId)
        {
            if (bookingId == Guid.Empty)
                throw new ArgumentException("Booking id must not be empty", nameof(bookingId));
            if (recoveryOptionId == Guid.Empty)
                throw new ArgumentException("Recovery option id must not be empty", nameof(recoveryOptionId));
            var booking = await _bookingRepo.GetByIdWithBookingSlotsNoTrackingAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
            var option = await _bookingRecoveryRepo.GetOptionByIdNoTrackingAsync(recoveryOptionId) ?? throw new KeyNotFoundException("Recovery option not found");
            if (option.Recovery?.BookingId != booking.Id)
                throw new InvalidOperationException("Recovery option does not belong to this booking");
            return await CalculateRecoveryDifferenceAsync(booking.FieldId, option.FieldId, booking.BookingSlots.Select(slot => slot.SlotId));
        }

        public async Task<RecoveryPriceDifferenceDto> CalculateRecoveryDifferenceAsync(Guid originalFieldId, Guid replacementFieldId, IEnumerable<Guid> slotIds)
        {
            if (originalFieldId == Guid.Empty)
                throw new ArgumentException("Original field id must not be empty", nameof(originalFieldId));
            if (replacementFieldId == Guid.Empty)
                throw new ArgumentException("Replacement field id must not be empty", nameof(replacementFieldId));
            if (originalFieldId == replacementFieldId)
                throw new ArgumentException("Original and replacement fields must differ", nameof(replacementFieldId));
            var requestedSlotIds = NormalizeSlotIds(slotIds);
            var originalPrice = await CalculateFieldPriceCoreAsync(originalFieldId, requestedSlotIds);
            var replacementPrice = await CalculateFieldPriceCoreAsync(replacementFieldId, requestedSlotIds);
            var difference = decimal.Round(replacementPrice.TotalPrice - originalPrice.TotalPrice, 0, MidpointRounding.AwayFromZero);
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

        public async Task ValidatePriceAsync(Guid bookingId, decimal expectedAmount)
        {
            if (bookingId == Guid.Empty)
                throw new ArgumentException("Booking id must not be empty", nameof(bookingId));
            var booking = await _bookingRepo.GetByIdWithBookingSlotsNoTrackingAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
            decimal actualAmount;
            if (booking.Status == BookingStatus.Pending)
            {
                var slotIds = booking.BookingSlots.Select(slot => slot.SlotId).ToList();
                if (slotIds.Count == 0)
                    throw new InvalidOperationException("Pending booking has no slots to price");
                var fieldPrice = await CalculateFieldPriceCoreAsync(booking.FieldId, slotIds);
                var bookingServices = await _bookingServiceRepo.GetByBookingIdAsync(bookingId);
                var serviceQuantities = GetBookingServiceQuantities(bookingServices);
                var servicePricing = await CalculateServicePriceCoreAsync(serviceQuantities);
                actualAmount = RoundMoney(fieldPrice.TotalPrice + servicePricing.TotalPrice);
            }
            else
            {
                actualAmount = RoundMoney(booking.TotalPrice);
            }
            var roundedExpectedAmount = RoundMoney(expectedAmount);
            if (roundedExpectedAmount != actualAmount)
            {
                throw new InvalidOperationException($"Price mismatch. Expected {FormatPrice(roundedExpectedAmount)}; actual {FormatPrice(actualAmount)}");
            }
        }

        private async Task<BookingPriceDto> CalculateBookingPriceCoreAsync(Guid fieldId, DateTime bookingDate, IReadOnlyList<Guid> slotIds, IReadOnlyList<(Guid ServiceId, int Quantity)> serviceQuantities)
        {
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
            var field = await _fieldRepo.GetByIdWithCenterNoTrackingAsync(fieldId) ?? throw new KeyNotFoundException("Field not found");
            var existingSlots = (await _timeSlotRepo.GetByIdsAsync(slotIds)).Select(slot => slot.Id).ToHashSet();
            var missingSlotIds = slotIds.Where(slotId => !existingSlots.Contains(slotId)).ToList();
            if (missingSlotIds.Count > 0)
                throw new KeyNotFoundException($"Time slots not found: {FormatIds(missingSlotIds)}");
            if (!field.PricePerSlot.HasValue)
                throw new InvalidOperationException("Field has no PricePerSlot configured");
            if (field.PricePerSlot.Value < 0m)
                throw new InvalidOperationException("Field PricePerSlot cannot be negative");
            var unitPrice = field.PricePerSlot.Value;
            var totalPrice = RoundMoney(unitPrice * slotIds.Count);
            return new FieldPricingResult(field.FieldName, slotIds.Count, unitPrice, totalPrice);
        }

        private async Task<ServicePricingResult> CalculateServicePriceCoreAsync(IReadOnlyList<(Guid ServiceId, int Quantity)> serviceQuantities)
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
                throw new InvalidOperationException($"Only Active services can be priced: {FormatIds(inactiveServiceIds)}");
            var negativePriceIds = serviceQuantities
                .Where(item => services[item.ServiceId].Price < 0m)
                .Select(item => item.ServiceId)
                .ToList();
            if (negativePriceIds.Count > 0)
                throw new InvalidOperationException($"Service prices cannot be negative: {FormatIds(negativePriceIds)}");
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

        private static List<Guid> NormalizeSlotIds(IEnumerable<Guid> slotIds)
        {
            ArgumentNullException.ThrowIfNull(slotIds);
            var ids = slotIds.ToList();
            if (ids.Count == 0)
                throw new ArgumentException("At least one slot must be provided", nameof(slotIds));
            if (ids.Any(id => id == Guid.Empty))
                throw new ArgumentException("Slot ids must not contain Guid.Empty", nameof(slotIds));
            if (ids.Distinct().Count() != ids.Count)
                throw new ArgumentException("Slot ids must not contain duplicates", nameof(slotIds));
            return ids;
        }

        private static List<(Guid ServiceId, int Quantity)> NormalizeRepeatedServiceIds(IEnumerable<Guid> serviceIds)
        {
            ArgumentNullException.ThrowIfNull(serviceIds);
            var ids = serviceIds.ToList();
            if (ids.Any(id => id == Guid.Empty))
                throw new ArgumentException("Service ids must not contain Guid.Empty", nameof(serviceIds));
            return ids.GroupBy(id => id)
                .Select(group => (ServiceId: group.Key, Quantity: group.Count()))
                .ToList();
        }

        private static List<(Guid ServiceId, int Quantity)> NormalizeServiceQuantities(IEnumerable<(Guid ServiceId, int Quantity)> services)
        {
            ArgumentNullException.ThrowIfNull(services);
            var items = services.ToList();
            if (items.Any(item => item.ServiceId == Guid.Empty))
                throw new ArgumentException("Service ids must not contain Guid.Empty", nameof(services));
            if (items.Any(item => item.Quantity <= 0))
                throw new ArgumentException("Service quantities must be positive", nameof(services));
            if (items.Select(item => item.ServiceId).Distinct().Count() != items.Count)
                throw new ArgumentException("Service ids must not contain duplicates in the quantity list", nameof(services));
            return items;
        }

        private static List<(Guid ServiceId, int Quantity)> GetBookingServiceQuantities(IEnumerable<BookingServices> bookingServices)
        {
            var items = bookingServices.ToList();
            if (items.Any(item => item.Quantity <= 0))
                throw new InvalidOperationException("Booking service quantities must be positive");
            return items.GroupBy(item => item.ServiceId)
                .Select(group => (ServiceId: group.Key, Quantity: group.Sum(item => item.Quantity)))
                .ToList();
        }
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
