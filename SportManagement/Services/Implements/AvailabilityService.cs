using SportManagement.DTOs.Availability.Responses;
using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class AvailabilityService : IAvailabilityService
{
    private readonly IFieldRepository _fields;
    private readonly ISportCenterRepository _centers;
    private readonly ITimeSlotRepository _timeSlots;
    private readonly IBookingSlotRepository _bookingSlots;
    private readonly IHoldSlotRepository _holds;
    private readonly IClock _clock;

    public AvailabilityService(IFieldRepository fields, ISportCenterRepository centers, ITimeSlotRepository timeSlots, IBookingSlotRepository bookingSlots, IHoldSlotRepository holds, IClock clock)
    {
        _fields = fields;
        _centers = centers;
        _timeSlots = timeSlots;
        _bookingSlots = bookingSlots;
        _holds = holds;
        _clock = clock;
    }

    // Implements Figure 20: Search Available Slots and Figure 21: Validate Booking Request.
    public async Task<FieldAvailabilityDto?> GetFieldAvailabilityAsync(Guid fieldId, DateTime bookingDate)
    {
        var field = await _fields.GetByIdAsync(fieldId);
        if (!IsEligible(field, bookingDate)) return null;

        var availableIds = (await GetAvailableSlotIdsCoreAsync(field, bookingDate)).ToHashSet();
        var slots = await _timeSlots.GetAllAsync();
        return new FieldAvailabilityDto
        {
            FieldId = fieldId,
            FieldName = field!.FieldName,
            BookingDate = bookingDate.Date,
            Slots = slots.Select(s => new AvailableSlotDto
            {
                SlotId = s.Id,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                IsAvailable = availableIds.Contains(s.Id)
            }).ToList()
        };
    }

    // Implements Figure 20: Search Available Slots for every active field in a center.
    public async Task<IEnumerable<FieldAvailabilityDto>> GetCenterAvailabilityAsync(Guid sportCenterId, DateTime bookingDate)
    {
        var center = await _centers.GetByIdAsync(sportCenterId);
        if (center is null || center.Status != SportCenterStatus.Active || DateOnly.FromDateTime(bookingDate.Date) < _clock.LocalToday)
            return Enumerable.Empty<FieldAvailabilityDto>();

        var fields = await _fields.GetByCenterAsync(sportCenterId);
        var result = new List<FieldAvailabilityDto>();
        foreach (var field in fields.Where(f => f.Status == FieldStatus.Active))
        {
            var availability = await GetFieldAvailabilityAsync(field.Id, bookingDate);
            if (availability is not null) result.Add(availability);
        }
        return result;
    }

    // Implements Figure 20: return only selectable slot identifiers.
    public async Task<IEnumerable<Guid>> GetAvailableSlotIdsAsync(Guid fieldId, DateTime bookingDate)
    {
        var field = await _fields.GetByIdAsync(fieldId);
        return !IsEligible(field, bookingDate)
            ? Enumerable.Empty<Guid>()
            : await GetAvailableSlotIdsCoreAsync(field!, bookingDate);
    }

    // Implements Figure 21: validate the selected slots before booking.
    public async Task<bool> AreSlotsAvailableAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds)
    {
        var requested = slotIds?.Distinct().ToList() ?? new List<Guid>();
        if (requested.Count == 0) return false;
        var available = (await GetAvailableSlotIdsAsync(fieldId, bookingDate)).ToHashSet();
        return requested.All(available.Contains);
    }

    // Implements Figure 21: reject an invalid date, field, slot, booking, or active hold.
    public async Task ValidateAvailabilityForBookingAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds)
    {
        var requested = slotIds?.Distinct().ToList() ?? new List<Guid>();
        if (requested.Count == 0) throw new ServiceValidationException("At least one time slot is required.");
        var field = await _fields.GetByIdAsync(fieldId);
        if (field is null) throw new ServiceNotFoundException("Field was not found.");
        if (!IsEligible(field, bookingDate)) throw new ServiceValidationException("The field or booking date is not eligible.");
        var available = (await GetAvailableSlotIdsCoreAsync(field, bookingDate)).ToHashSet();
        var invalid = requested.Where(id => !available.Contains(id)).ToList();
        if (invalid.Count > 0) throw new ServiceConflictException("One or more requested slots are unavailable.");
    }

    private async Task<IEnumerable<Guid>> GetAvailableSlotIdsCoreAsync(Fields field, DateTime bookingDate)
    {
        var all = (await _timeSlots.GetAllAsync()).ToList();
        var booked = (await _bookingSlots.GetBookedSlotIdsAsync(field.Id, bookingDate.Date, new[] { BookingStatus.Pending, BookingStatus.Confirmed })).ToHashSet();
        var now = _clock.UtcNow;
        var held = new HashSet<Guid>();
        // ASSUMPTION: active holds reserve slots for availability purposes until they expire or are released.
        foreach (var slot in all)
            if (await _holds.HasActiveHoldAsync(field.Id, slot.Id, bookingDate.Date, now)) held.Add(slot.Id);

        var currentTime = DateOnly.FromDateTime(bookingDate.Date) == _clock.LocalToday ? TimeOnly.FromDateTime(_clock.LocalNow) : (TimeOnly?)null;
        return all.Where(slot => !booked.Contains(slot.Id) && !held.Contains(slot.Id) &&
            (!currentTime.HasValue || !slot.StartTime.HasValue || slot.StartTime.Value > currentTime.Value)).Select(slot => slot.Id);
    }

    private bool IsEligible(Fields? field, DateTime date) =>
        field is not null && field.Status == FieldStatus.Active && field.SportCenter?.Status == SportCenterStatus.Active && DateOnly.FromDateTime(date.Date) >= _clock.LocalToday;
}
