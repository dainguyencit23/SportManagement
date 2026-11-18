using System.Security.Cryptography;
using SportManagement.DTOs.Bookings.Requests;
using SportManagement.DTOs.Bookings.Responses;
using SportManagement.DTOs.Page;
using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class BookingService : IBookingService
{
    private readonly IBookingRepository _bookings;
    private readonly IFieldRepository _fields;
    private readonly ITimeSlotRepository _timeSlots;
    private readonly IAvailabilityService _availability;
    private readonly IBookingSlotService _bookingSlots;
    private readonly IBookingExtraService _bookingExtras;
    private readonly IPricingService _pricing;
    private readonly IHoldSlotService _holds;
    private readonly IHoldSlotRepository _holdRepository;
    private readonly IRefundService _refunds;
    private readonly IBookingRecoveryService _recovery;
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationService _notifications;
    private readonly IClock _clock;

    public BookingService(IBookingRepository bookings, IFieldRepository fields, ITimeSlotRepository timeSlots, IAvailabilityService availability, IBookingSlotService bookingSlots, IBookingExtraService bookingExtras, IPricingService pricing, IHoldSlotService holds, IHoldSlotRepository holdRepository, IRefundService refunds, IBookingRecoveryService recovery, IUserRepository users, IUnitOfWork unitOfWork, INotificationService notifications, IClock clock)
    {
        _bookings = bookings;
        _fields = fields;
        _timeSlots = timeSlots;
        _availability = availability;
        _bookingSlots = bookingSlots;
        _bookingExtras = bookingExtras;
        _pricing = pricing;
        _holds = holds;
        _holdRepository = holdRepository;
        _refunds = refunds;
        _recovery = recovery;
        _users = users;
        _unitOfWork = unitOfWork;
        _notifications = notifications;
        _clock = clock;
    }

    // Implements Figure 21: release the player's matching hold, revalidate, price, and create Pending booking.
    public async Task<BookingDetailDto> CreateAsync(Guid userId, CreateBookingDto request)
    {
        var date = request.BookingDate?.Date ?? throw new ServiceValidationException("Booking date is required.");
        var slotIds = request.TimeSlotIds?.Distinct().ToList() ?? new List<Guid>();
        var selections = GetServiceSelections(request);
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            var activeHolds = await _holdRepository.GetActiveByUserIdAsync(userId, _clock.UtcNow);
            foreach (var hold in activeHolds.Where(h => h.FieldId == request.FieldId && h.BookingDate.Date == date && slotIds.All(id => h.TimeSlots.Any(x => x.TimeSlotId == id))))
                await _holds.ReleaseAsync(hold.Id, userId);

            await _availability.ValidateAvailabilityForBookingAsync(request.FieldId, date, slotIds);
            await _bookingExtras.ValidateServicesAsync(selections.Select(x => x.ServiceId));
            var price = await _pricing.CalculateBookingPriceAsync(request.FieldId, date, slotIds, selections.SelectMany(x => Enumerable.Repeat(x.ServiceId, x.Quantity)));
            var booking = new Bookings { UserId = userId, FieldId = request.FieldId, BookingDate = date, TotalPrice = price.TotalPrice, Status = BookingStatus.Pending, CheckInCode = GenerateCheckInCode() };
            await _bookings.AddAsync(booking);
            await _bookingSlots.AddSlotsAsync(booking.Id, slotIds);
            foreach (var selection in selections) await _bookingExtras.AddServiceAsync(booking.Id, selection.ServiceId, selection.Quantity);
            await _unitOfWork.CommitAsync();
            return await GetOwnedDetailAsync(booking.Id, userId) ?? throw new ServiceNotFoundException("Created booking could not be loaded.");
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    // Implements Figure 23_A/C/D: Player, center owner, or Admin may view booking details.
    public async Task<BookingDetailDto?> GetByIdAsync(Guid bookingId, Guid requesterId)
    {
        var booking = await _bookings.GetByIdAsync(bookingId);
        if (booking is null) return null;
        if (!await IsAuthorizedAsync(booking, requesterId)) throw new ServiceForbiddenException("You are not authorized to view this booking.");
        return ToDetail(booking);
    }

    // Implements Figure 23_A: return the player's paged booking history.
    public async Task<PagedResultDto<BookingResponseDto>> GetByUserAsync(Guid userId, PaginationParams parameters)
    {
        var (items, count) = await _bookings.GetByUserIdAsync(userId, parameters.PageNumber, parameters.PageSize);
        return new PagedResultDto<BookingResponseDto>(items.Select(ToResponse).ToList(), count, parameters.PageNumber, parameters.PageSize);
    }

    // Implements Figure 23_D: return the paged admin booking view.
    public async Task<PagedResultDto<BookingResponseDto>> GetAllAsync(PaginationParams parameters)
    {
        var (items, count) = await _bookings.GetAllAsync(parameters.PageNumber, parameters.PageSize);
        return new PagedResultDto<BookingResponseDto>(items.Select(ToResponse).ToList(), count, parameters.PageNumber, parameters.PageSize);
    }

    // Implements the conservative Figure 21 update path and recalculates the current price.
    public async Task<BookingDetailDto> UpdateAsync(Guid bookingId, Guid userId, UpdateBookingDto request)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        EnsurePlayerOwner(booking, userId);
        EnsureUpdateAllowed(booking);
        var fieldId = request.FieldId ?? booking.FieldId;
        var date = request.BookingDate?.Date ?? booking.BookingDate ?? throw new ServiceValidationException("Booking date is required.");
        var slotIds = request.TimeSlotIds?.Distinct().ToList();
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            if (slotIds is not null)
            {
                await _availability.ValidateAvailabilityForBookingAsync(fieldId, date, slotIds);
                foreach (var old in await _bookingSlots.GetByBookingIdAsync(booking.Id)) await _bookingSlots.RemoveSlotAsync(booking.Id, old.SlotId);
                booking.FieldId = fieldId;
                booking.BookingDate = date;
                await _bookings.UpdateAsync(booking);
                await _bookingSlots.AddSlotsAsync(booking.Id, slotIds);
            }
            else
            {
                booking.FieldId = fieldId;
                booking.BookingDate = date;
                await _bookings.UpdateAsync(booking);
            }
            var currentSlots = (await _bookingSlots.GetByBookingIdAsync(booking.Id)).Select(x => x.SlotId);
            var currentServices = (await _bookingExtras.GetByBookingIdAsync(booking.Id)).SelectMany(x => Enumerable.Repeat(x.ServiceId, x.Quantity));
            booking.TotalPrice = (await _pricing.CalculateBookingPriceAsync(booking.FieldId, booking.BookingDate.Value, currentSlots, currentServices)).TotalPrice;
            await _bookings.UpdateAsync(booking);
            await _unitOfWork.CommitAsync();
            return await GetOwnedDetailAsync(booking.Id, userId) ?? throw new ServiceNotFoundException("Booking could not be loaded.");
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    // Implements Figure 35: Player cancellation refunds the net paid amount; Owner uses recovery workflow.
    public async Task CancelAsync(Guid bookingId, Guid userId, string? reason)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        if (booking.Field is null || (await _fields.GetByIdAsync(booking.FieldId)) is not { } field) throw new ServiceNotFoundException("Booking field was not found.");
        var isAdmin = await IsAdminAsync(userId);
        var isPlayer = booking.UserId == userId;
        var isOwner = field.SportCenter?.OwnerId == userId;
        if (!isPlayer && !isOwner && !isAdmin) throw new ServiceForbiddenException("You are not authorized to cancel this booking.");
        if (isOwner && !isPlayer && !isAdmin)
        {
            await _recovery.HandleOwnerCancellationAsync(booking, userId, reason);
            return;
        }
        if (booking.Status != BookingStatus.Confirmed) throw new ServiceInvalidStateException("Only confirmed bookings can be cancelled.");
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = _clock.UtcNow;
            booking.CancellationReason = reason;
            await _bookings.UpdateAsync(booking);
            var payment = (await GetSucceededPaymentsAsync(booking.Id)).FirstOrDefault();
            if (payment is not null) await _refunds.RequestRefundAsync(booking.UserId, new DTOs.Refunds.Requests.RefundRequestDto { PaymentId = payment.Id, Reason = reason });
            await _unitOfWork.CommitAsync();
            await _notifications.NotifyAsync(booking.UserId, booking.Id, "Booking cancelled", reason ?? "Your booking was cancelled.");
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    // Implements Figure 21: Pending to Confirmed after successful payment.
    public async Task ConfirmAsync(Guid bookingId)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        Transition(booking, BookingStatus.Confirmed);
        await _bookings.UpdateAsync(booking);
        await _notifications.NotifyAsync(booking.UserId, booking.Id, "Booking confirmed", "Your booking has been confirmed.");
    }

    // Implements Figure 21 failure branch: cancel a rejected booking and request its refund.
    public async Task RejectAsync(Guid bookingId, string reason)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        Transition(booking, BookingStatus.Cancelled);
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            booking.CancelledAt = _clock.UtcNow;
            booking.CancellationReason = reason;
            await _bookings.UpdateAsync(booking);
            var payment = (await GetSucceededPaymentsAsync(booking.Id)).FirstOrDefault();
            if (payment is not null) await _refunds.RequestRefundAsync(booking.UserId, new DTOs.Refunds.Requests.RefundRequestDto { PaymentId = payment.Id, Reason = reason });
            await _unitOfWork.CommitAsync();
            await _notifications.NotifyAsync(booking.UserId, booking.Id, "Booking rejected", reason);
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    // Implements Figure 24: validate code, confirmed status, venue-local booking window, then complete.
    public async Task CheckInAsync(Guid bookingId, string checkInCode)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        if (!string.Equals(booking.CheckInCode, checkInCode, StringComparison.Ordinal)) throw new ServiceValidationException("The check-in code is invalid.");
        EnsureCheckInWindow(booking);
        Transition(booking, BookingStatus.Completed);
        await _bookings.UpdateAsync(booking);
        await _notifications.NotifyAsync(booking.UserId, booking.Id, "Booking checked in", "Your booking has been checked in.");
    }

    // Implements Figure 24: complete a confirmed booking.
    public async Task CompleteAsync(Guid bookingId)
    {
        var booking = await _bookings.GetByIdAsync(bookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        Transition(booking, BookingStatus.Completed);
        await _bookings.UpdateAsync(booking);
    }

    // Implements Figure 35 validation branch without side effects.
    public async Task<bool> CanCancelAsync(Guid bookingId, Guid userId)
    {
        var booking = await _bookings.GetByIdAsync(bookingId);
        if (booking is null || booking.Status != BookingStatus.Confirmed) return false;
        var field = await _fields.GetByIdAsync(booking.FieldId);
        return booking.UserId == userId || field?.SportCenter?.OwnerId == userId || await IsAdminAsync(userId);
    }

    private async Task<bool> IsAuthorizedAsync(Bookings booking, Guid userId)
    {
        if (booking.UserId == userId || await IsAdminAsync(userId)) return true;
        var field = await _fields.GetByIdAsync(booking.FieldId);
        return field?.SportCenter?.OwnerId == userId;
    }

    private async Task<bool> IsAdminAsync(Guid userId)
    {
        var user = await _users.GetByIdAsync(userId);
        return user?.UserRoles.Any(x => string.Equals(x.Role?.RoleName, "Admin", StringComparison.OrdinalIgnoreCase)) == true;
    }

    private async Task<IEnumerable<Payments>> GetSucceededPaymentsAsync(Guid bookingId) =>
        await _bookings.GetByIdAsync(bookingId) is { } booking ? booking.Payments.Where(x => x.Status == PaymentStatus.Succeeded) : Enumerable.Empty<Payments>();

    private static List<BookingServiceSelectionDto> GetServiceSelections(CreateBookingDto request)
    {
        var selections = request.Services?.Where(x => x.ServiceId != Guid.Empty).Select(x => new BookingServiceSelectionDto { ServiceId = x.ServiceId, Quantity = x.Quantity }).ToList() ?? new();
        foreach (var id in request.ServiceIds ?? Enumerable.Empty<Guid>()) if (!selections.Any(x => x.ServiceId == id)) selections.Add(new BookingServiceSelectionDto { ServiceId = id, Quantity = 1 });
        if (selections.Any(x => x.Quantity <= 0)) throw new ServiceValidationException("Service quantity must be greater than zero.");
        return selections;
    }

    private static void EnsurePlayerOwner(Bookings booking, Guid userId)
    {
        if (booking.UserId != userId) throw new ServiceForbiddenException("You do not own this booking.");
    }

    private static void EnsureUpdateAllowed(Bookings booking)
    {
        // ASSUMPTION: updates are allowed only while a booking is pending or confirmed.
        if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed)) throw new ServiceInvalidStateException("Only pending or confirmed bookings can be updated.");
    }

    private static void Transition(Bookings booking, BookingStatus target)
    {
        var valid = (booking.Status, target) switch
        {
            (BookingStatus.Pending, BookingStatus.Confirmed) => true,
            (BookingStatus.Pending, BookingStatus.Cancelled) => true,
            (BookingStatus.Confirmed, BookingStatus.Completed) => true,
            (BookingStatus.Confirmed, BookingStatus.Cancelled) => true,
            _ => false
        };
        if (!valid) throw new ServiceInvalidStateException($"Booking cannot transition from {booking.Status} to {target}.");
        booking.Status = target;
    }

    private void EnsureCheckInWindow(Bookings booking)
    {
        if (booking.Status != BookingStatus.Confirmed) throw new ServiceInvalidStateException("Only confirmed bookings can be checked in.");
        var starts = booking.BookingSlots.Where(x => x.Slot?.StartTime.HasValue == true).Select(x => x.Slot!.StartTime!.Value).ToList();
        var ends = booking.BookingSlots.Where(x => x.Slot?.EndTime.HasValue == true).Select(x => x.Slot!.EndTime!.Value).ToList();
        if (booking.BookingDate is null || starts.Count == 0 || ends.Count == 0) throw new ServiceValidationException("Booking time information is unavailable.");
        var start = booking.BookingDate.Value.Date.Add(starts.Min().ToTimeSpan());
        var end = booking.BookingDate.Value.Date.Add(ends.Max().ToTimeSpan());
        if (_clock.LocalNow < start || _clock.LocalNow > end) throw new ServiceValidationException("The booking is outside its check-in window.");
    }

    private async Task<BookingDetailDto?> GetOwnedDetailAsync(Guid id, Guid userId) => await GetByIdAsync(id, userId);
    private static string GenerateCheckInCode() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
    private static BookingResponseDto ToResponse(Bookings x) => new() { Id = x.Id, UserId = x.UserId, FieldId = x.FieldId, BookingDate = x.BookingDate, TotalPrice = x.TotalPrice, Status = x.Status, CheckInCode = x.CheckInCode, CreatedAt = x.CreatedAt, CancelledAt = x.CancelledAt, CancellationReason = x.CancellationReason };
    private static BookingDetailDto ToDetail(Bookings x) => new() { Id = x.Id, UserId = x.UserId, FieldId = x.FieldId, BookingDate = x.BookingDate, TotalPrice = x.TotalPrice, Status = x.Status, CheckInCode = x.CheckInCode, CreatedAt = x.CreatedAt, CancelledAt = x.CancelledAt, CancellationReason = x.CancellationReason, BookingSlots = x.BookingSlots.Select(s => new DTOs.BookingSlots.Responses.BookingSlotDto { Id = s.Id, BookingId = s.BookingId, SlotId = s.SlotId, StartTime = s.Slot?.StartTime, EndTime = s.Slot?.EndTime }).ToList(), BookingServices = x.BookingServices.Select(s => new DTOs.BookingServices.Responses.BookingServiceDto { Id = s.Id, BookingId = s.BookingId, ServiceId = s.ServiceId, ServiceName = s.Service?.ServiceName ?? string.Empty, Quantity = s.Quantity, Price = s.Price }).ToList(), Payments = x.Payments.Select(p => new DTOs.Payments.Responses.PaymentResponseDto { Id = p.Id, BookingId = p.BookingId, Amount = p.Amount, PaymentMethod = p.PaymentMethod, Status = p.Status, PaidAt = p.PaidAt, CreatedAt = p.CreatedAt }).ToList() };
}
