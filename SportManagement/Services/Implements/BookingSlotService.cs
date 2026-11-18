using SportManagement.DTOs.BookingSlots.Responses;
using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class BookingSlotService : IBookingSlotService
{
    private readonly IBookingSlotRepository _bookingSlots;
    private readonly IBookingRepository _bookings;
    private readonly ITimeSlotRepository _timeSlots;
    private readonly IAvailabilityService _availability;

    public BookingSlotService(IBookingSlotRepository bookingSlots, IBookingRepository bookings, ITimeSlotRepository timeSlots, IAvailabilityService availability)
    {
        _bookingSlots = bookingSlots;
        _bookings = bookings;
        _timeSlots = timeSlots;
        _availability = availability;
    }

    // Implements Figures 21, 22, 27 and 36e: load booking slots.
    public async Task<IEnumerable<BookingSlotDto>> GetByBookingIdAsync(Guid bookingId)
    {
        var rows = await _bookingSlots.GetByBookingIdAsync(bookingId);
        return rows.Select(x => new BookingSlotDto { Id = x.Id, BookingId = x.BookingId, SlotId = x.SlotId, StartTime = x.Slot?.StartTime, EndTime = x.Slot?.EndTime });
    }

    // Implements Figures 20 and 21: identify occupied slots.
    public Task<IEnumerable<Guid>> GetBookedSlotIdsAsync(Guid fieldId, DateTime bookingDate) =>
        _bookingSlots.GetBookedSlotIdsAsync(fieldId, bookingDate.Date, new[] { BookingStatus.Pending, BookingStatus.Confirmed });

    // Implements Figure 21: add only distinct, currently available slots.
    public async Task AddSlotsAsync(Guid bookingId, IEnumerable<Guid> slotIds)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        var requested = slotIds?.Distinct().ToList() ?? new List<Guid>();
        if (requested.Count == 0) throw new ServiceValidationException("At least one time slot is required.");
        await _availability.ValidateAvailabilityForBookingAsync(booking.FieldId, booking.BookingDate ?? throw new ServiceValidationException("Booking date is required."), requested);
        var existing = (await _bookingSlots.GetByBookingIdAsync(bookingId)).Select(x => x.SlotId).ToHashSet();
        if (requested.Any(existing.Contains)) throw new ServiceConflictException("A booking cannot contain duplicate time slots.");
        var slots = new List<BookingSlots>();
        foreach (var id in requested)
        {
            if (await _timeSlots.GetByIdAsync(id) is null) throw new ServiceNotFoundException("A requested time slot was not found.");
            slots.Add(new BookingSlots { BookingId = bookingId, SlotId = id });
        }
        await _bookingSlots.AddRangeAsync(slots);
    }

    // Implements Figure 36e: release one reserved slot; booking status remains the source of occupancy.
    public async Task RemoveSlotAsync(Guid bookingId, Guid slotId)
    {
        var row = (await _bookingSlots.GetByBookingIdAsync(bookingId)).FirstOrDefault(x => x.SlotId == slotId);
        if (row is not null) await _bookingSlots.DeleteAsync(row.Id);
    }
}
