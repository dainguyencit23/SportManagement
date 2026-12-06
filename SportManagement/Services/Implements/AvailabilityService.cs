using SportManagement.DTOs.Availability.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
using SportManagement.Extensions;

namespace SportManagement.Services.Implements
{
    public class AvailabilityService : IAvailabilityService
    {
        private readonly IBookingSlotService _bookingSlotService;
        private readonly IFieldRepository _fieldRepo;
        private readonly ISportCenterRepository _sportCenterRepo;
        private readonly ITimeSlotRepository _timeSlotRepo;
        private readonly IHoldSlotRepository _holdSlotRepo;

        public AvailabilityService(IBookingSlotService bookingSlotService, IFieldRepository fieldRepo, ISportCenterRepository sportCenterRepo, ITimeSlotRepository timeSlotRepo, IHoldSlotRepository holdSlotRepo)
        {
            _bookingSlotService = bookingSlotService;
            _fieldRepo = fieldRepo;
            _sportCenterRepo = sportCenterRepo;
            _timeSlotRepo = timeSlotRepo;
            _holdSlotRepo = holdSlotRepo;
        }

        public async Task<FieldAvailabilityDto?> GetFieldAvailabilityAsync(Guid fieldId, DateTime bookingDate)
        {
            var localNow = DateTime.UtcNow.AddHours(7);
            var date = DateOnly.FromDateTime(bookingDate);
            if (date < DateOnly.FromDateTime(localNow))
                return null;
            var field = await _fieldRepo.GetByIdWithCenterNoTrackingAsync(fieldId);
            if (!IsBookable(field))
                return null;
            var timeSlots = (await _timeSlotRepo.GetAllAsync()).ToList();
            var availability = await GetAvailabilityMapAsync(field!, date, timeSlots, localNow, GetUtcNow(), excludeHoldUserId: null);
            return MapFieldAvailability(field!, date, timeSlots, availability);
        }

        public async Task<IEnumerable<FieldAvailabilityDto>> GetCenterAvailabilityAsync(Guid sportCenterId, DateTime bookingDate, string? fieldType = null)
        {
            var localNow = DateTime.UtcNow.AddHours(7);
            var date = DateOnly.FromDateTime(bookingDate);
            if (date < DateOnly.FromDateTime(localNow))
                return Array.Empty<FieldAvailabilityDto>();
            var center = await _sportCenterRepo.GetActiveDetailAsync(sportCenterId);
            if (center == null)
                return Array.Empty<FieldAvailabilityDto>();
            var requestedFieldType = string.IsNullOrWhiteSpace(fieldType) ? null : fieldType.Trim();
            var fields = center.Fields
                .Where(field => field.Status == FieldStatus.Active)
                .Where(field => requestedFieldType == null ||
                    string.Equals(field.FieldType?.Trim(), requestedFieldType, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (fields.Count == 0)
                return Array.Empty<FieldAvailabilityDto>();
            var timeSlots = (await _timeSlotRepo.GetAllAsync()).ToList();
            var utcNow = DateTime.UtcNow;
            var results = new List<FieldAvailabilityDto>(fields.Count);
            foreach (var field in fields)
            {
                var availability = await GetAvailabilityMapAsync(field, date, timeSlots, localNow, utcNow, excludeHoldUserId: null);
                results.Add(MapFieldAvailability(field, date, timeSlots, availability));
            }
            return results;
        }

        public async Task<IEnumerable<Guid>> GetAvailableSlotIdsAsync(Guid fieldId, DateTime bookingDate)
        {
            var availability = await GetFieldAvailabilityAsync(fieldId, bookingDate);
            return availability?.Slots
                .Where(slot => slot.IsAvailable)
                .Select(slot => slot.SlotId)
                .ToList() ?? new List<Guid>();
        }

        public async Task<bool> AreSlotsAvailableAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, Guid? excludeHoldUserId = null)
        {
            if (!TryNormalizeSlotIds(slotIds, out var requestedSlotIds))
                return false;
            var localNow = GetLocalNow();
            var date = DateOnly.FromDateTime(bookingDate);
            if (date < DateOnly.FromDateTime(localNow))
                return false;
            var field = await _fieldRepo.GetByIdWithCenterNoTrackingAsync(fieldId);
            if (!IsBookable(field))
                return false;
            var timeSlots = (await _timeSlotRepo.GetByIdsAsync(requestedSlotIds)).ToList();
            if (timeSlots.Count != requestedSlotIds.Count)
                return false;
            var availability = await GetAvailabilityMapAsync(field!, date, timeSlots, localNow, GetUtcNow(), excludeHoldUserId);
            return requestedSlotIds.All(slotId => availability[slotId]);
        }

        public async Task ValidateAvailabilityForBookingAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, Guid? excludeHoldUserId = null)
        {
            var requestedSlotIds = NormalizeSlotIds(slotIds);
            var field = await _fieldRepo.GetByIdWithCenterNoTrackingAsync(fieldId) ?? throw new KeyNotFoundException("Field not found.");
            var localNow = GetLocalNow();
            var date = DateOnly.FromDateTime(bookingDate);
            if (date < DateOnly.FromDateTime(localNow))
                throw new InvalidOperationException("The booking date cannot be in the past.");
            if (!IsBookable(field))
                throw new InvalidOperationException("The field and its sport center must be Active to book.");
            var timeSlots = (await _timeSlotRepo.GetByIdsAsync(requestedSlotIds)).ToList();
            var foundSlotIds = timeSlots.Select(slot => slot.Id).ToHashSet();
            var missingSlotIds = requestedSlotIds.Where(slotId => !foundSlotIds.Contains(slotId)).ToList();
            if (missingSlotIds.Count > 0)
                throw new KeyNotFoundException($"Time slots not found: {FormatSlotIds(missingSlotIds)}.");
            var availability = await GetAvailabilityMapAsync(field, date, timeSlots, localNow, GetUtcNow(), excludeHoldUserId);
            var unavailableSlotIds = requestedSlotIds.Where(slotId => !availability[slotId]).ToList();
            if (unavailableSlotIds.Count > 0)
                throw new InvalidOperationException($"These slots are unavailable: {FormatSlotIds(unavailableSlotIds)}.");
        }

        public async Task EnsureConsecutiveSlotsAsync(IEnumerable<Guid> slotIds)
        {
            var requestedSlotIds = NormalizeSlotIds(slotIds);
            if (requestedSlotIds.Count <= 1)
                return;
            var timeSlots = (await _timeSlotRepo.GetByIdsAsync(requestedSlotIds)).ToList();
            if (timeSlots.Count != requestedSlotIds.Count)
                throw new KeyNotFoundException("One or more time slots were not found.");
            if (timeSlots.Any(slot => !slot.StartTime.HasValue || !slot.EndTime.HasValue))
                throw new InvalidOperationException("Every time slot must have a start and an end time.");
            var ordered = timeSlots.OrderBy(slot => slot.StartTime!.Value).ToList();
            for (var index = 1; index < ordered.Count; index++)
            {
                if (ordered[index - 1].EndTime!.Value != ordered[index].StartTime!.Value)
                    throw new InvalidOperationException("Only consecutive time slots can be booked together.");
            }
        }

        private async Task<Dictionary<Guid, bool>> GetAvailabilityMapAsync(Fields field, DateOnly bookingDate, IReadOnlyCollection<TimeSlots> timeSlots, DateTime localNow, DateTime utcNow, Guid? excludeHoldUserId)
        {
            var bookingDateTime = bookingDate.ToDateTime(TimeOnly.MinValue);
            var bookedSlotIds = (await _bookingSlotService.GetBookedSlotIdsAsync(field.Id, bookingDateTime)).ToHashSet();
            var activeHolds = await _holdSlotRepo.GetActiveByFieldAndDateAsync(field.Id, bookingDate, utcNow);
            var heldSlotIds = activeHolds
                .Where(hold => !excludeHoldUserId.HasValue || hold.UserId != excludeHoldUserId.Value)
                .SelectMany(hold => hold.TimeSlots)
                .Select(detail => detail.TimeSlotId)
                .ToHashSet();
            var today = DateOnly.FromDateTime(localNow);
            var currentTime = TimeOnly.FromDateTime(localNow);
            return timeSlots.ToDictionary(
                slot => slot.Id,
                slot => !bookedSlotIds.Contains(slot.Id)
                    && !heldSlotIds.Contains(slot.Id)
                    && !(bookingDate == today && slot.StartTime.HasValue && slot.StartTime.Value <= currentTime));
        }

        private static FieldAvailabilityDto MapFieldAvailability(Fields field, DateOnly bookingDate, IEnumerable<TimeSlots> timeSlots, IReadOnlyDictionary<Guid, bool> availability)
        {
            return new FieldAvailabilityDto
            {
                FieldId = field.Id,
                FieldName = field.FieldName,
                BookingDate = bookingDate,
                Slots = timeSlots.Select(slot => new AvailableSlotDto
                {
                    SlotId = slot.Id,
                    StartTime = slot.StartTime,
                    EndTime = slot.EndTime,
                    IsAvailable = availability[slot.Id]
                }).ToList()
            };
        }

        private static bool IsBookable(Fields? field)
        {
            return field?.Status == FieldStatus.Active && field.SportCenter?.Status == SportCenterStatus.Active;
        }

        private static List<Guid> NormalizeSlotIds(IEnumerable<Guid> slotIds)
        {
            ArgumentNullException.ThrowIfNull(slotIds);
            var requestedSlotIds = slotIds.ToList();
            if (requestedSlotIds.Count == 0)
                throw new ArgumentException("At least one slot must be provided.", nameof(slotIds));
            if (requestedSlotIds.Distinct().Count() != requestedSlotIds.Count)
                throw new ArgumentException("Slot IDs must not contain duplicates.", nameof(slotIds));
            if (requestedSlotIds.Any(slotId => slotId == Guid.Empty))
                throw new ArgumentException("Slot IDs must not contain empty GUIDs.", nameof(slotIds));
            return requestedSlotIds;
        }

        private static bool TryNormalizeSlotIds(IEnumerable<Guid>? slotIds, out List<Guid> requestedSlotIds)
        {
            requestedSlotIds = new List<Guid>();
            if (slotIds == null)
                return false;
            requestedSlotIds = slotIds.ToList();
            return requestedSlotIds.Count > 0
                && requestedSlotIds.All(slotId => slotId != Guid.Empty)
                && requestedSlotIds.Distinct().Count() == requestedSlotIds.Count;
        }

        private static string FormatSlotIds(IEnumerable<Guid> slotIds)
        {
            return string.Join(", ", slotIds);
        }

        private static DateTime GetLocalNow() => AppTime.Now;

        private static DateTime GetUtcNow() => DateTime.UtcNow;
    }
}
