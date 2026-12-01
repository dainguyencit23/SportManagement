using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.DTOs.BookingServices.Responses;
using SportManagement.DTOs.BookingSlots.Responses;
using SportManagement.DTOs.Bookings.Requests;
using SportManagement.DTOs.Bookings.Responses;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Payments.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Exceptions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    /// <summary>Implements booking creation, queries, updates, and guarded status transitions.</summary>
    public class BookingService : IBookingService
    {
        private readonly IBookingRepository _bookingRepo;
        private readonly IBookingSlotService _bookingSlotService;
        private readonly IAvailabilityService _availabilityService;
        private readonly IPricingService _pricingService;
        private readonly IHoldSlotService _holdSlotService;
        private readonly IBookingExtraService _bookingExtraService;
        private readonly INotificationService _notificationService;
        private readonly AppDbContext _context;
        private readonly ILogger<BookingService> _logger;

        /// <summary>Initializes the booking service with booking dependencies.</summary>
        public BookingService(
            IBookingRepository bookingRepo,
            IBookingSlotService bookingSlotService,
            IAvailabilityService availabilityService,
            IPricingService pricingService,
            IHoldSlotService holdSlotService,
            IBookingExtraService bookingExtraService,
            INotificationService notificationService,
            AppDbContext context,
            ILogger<BookingService> logger)
        {
            _bookingRepo = bookingRepo;
            _bookingSlotService = bookingSlotService;
            _availabilityService = availabilityService;
            _pricingService = pricingService;
            _holdSlotService = holdSlotService;
            _bookingExtraService = bookingExtraService;
            _notificationService = notificationService;
            _context = context;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<BookingDetailDto> CreateAsync(Guid userId, CreateBookingDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request.TimeSlotIds);
            ArgumentNullException.ThrowIfNull(request.ServiceIds);

            if (!request.BookingDate.HasValue)
                throw new ArgumentException("A booking date is required.", nameof(request));

            var slotIds = NormalizeSlotIds(request.TimeSlotIds);
            var serviceQuantities = NormalizeServiceQuantities(request.ServiceIds);
            var bookingDate = request.BookingDate.Value;
            var bookingDateTime = bookingDate.ToDateTime(TimeOnly.MinValue);

            var bookingId = await ExecuteSerializableTransactionAsync(async () =>
            {
                var matchingHolds = (await _holdSlotService.GetActiveByUserAsync(userId))
                    .Where(hold => hold.FieldId == request.FieldId
                        && hold.BookingDate == bookingDate
                        && hold.TimeSlotIds.Any(slotIds.Contains))
                    .ToList();

                // ASSUMPTION: A hold matches when it shares the requested field/date and at least one requested slot; releasing it releases the entire hold.
                foreach (var hold in matchingHolds)
                    await _holdSlotService.ValidateOwnershipAsync(hold.HoldSlotId, userId);

                // RULE: The player's own active holds are excluded; other users' holds remain blocking.
                await _availabilityService.ValidateAvailabilityForBookingAsync(
                    request.FieldId,
                    bookingDateTime,
                    slotIds,
                    excludeHoldUserId: userId);

                var fieldPrice = await _pricingService.CalculateFieldPriceAsync(request.FieldId, slotIds);
                var booking = new Bookings
                {
                    UserId = userId,
                    FieldId = request.FieldId,
                    BookingDate = bookingDate,
                    Status = BookingStatus.Pending,
                    CheckInCode = GenerateCheckInCode()
                };

                await _bookingRepo.AddAsync(booking);

                // RULE: Persist the Pending booking before adding slots because slot rows require its BookingId.
                await _bookingSlotService.AddSlotsAsync(booking.Id, slotIds);

                foreach (var service in serviceQuantities)
                    await _bookingExtraService.AddServiceAsync(booking.Id, service.ServiceId, service.Quantity);

                // RULE: Extra totals use BookingServices.Price snapshots, not later service prices.
                booking.TotalPrice = fieldPrice + await _bookingExtraService.CalculateTotalAsync(booking.Id);
                await _bookingRepo.UpdateAsync(booking);

                foreach (var hold in matchingHolds)
                    await _holdSlotService.ReleaseAsync(hold.HoldSlotId, userId);

                return booking.Id;
            });

            await NotifySafelyAsync(
                () => _notificationService.NotifyBookingCreatedAsync(bookingId),
                "created",
                bookingId);

            return await GetBookingDetailAsync(bookingId);
        }

        /// <inheritdoc />
        public async Task<BookingDetailDto> GetByIdAsync(Guid bookingId, Guid requesterId)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(requesterId, nameof(requesterId));

            var booking = await _bookingRepo.GetByIdAsync(bookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            if (booking.UserId != requesterId && booking.Field?.SportCenter?.OwnerId != requesterId)
                throw new InvalidOperationException("The requester is not allowed to view this booking.");

            return MapToDetailDto(booking);
        }

        /// <inheritdoc />
        public async Task<PagedResultDto<BookingResponseDto>> GetByUserAsync(Guid userId, PaginationParams pagination)
        {
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(pagination);

            var (items, totalCount) = await _bookingRepo.GetByUserIdAsync(
                userId,
                pagination.PageNumber,
                pagination.PageSize);

            return new PagedResultDto<BookingResponseDto>(
                items.Select(MapToResponseDto).ToList(),
                totalCount,
                pagination.PageNumber,
                pagination.PageSize);
        }

        /// <inheritdoc />
        public async Task<PagedResultDto<BookingResponseDto>> GetAllAsync(PaginationParams pagination)
        {
            ArgumentNullException.ThrowIfNull(pagination);

            var (items, totalCount) = await _bookingRepo.GetAllAsync(
                pagination.PageNumber,
                pagination.PageSize);

            return new PagedResultDto<BookingResponseDto>(
                items.Select(MapToResponseDto).ToList(),
                totalCount,
                pagination.PageNumber,
                pagination.PageSize);
        }

        /// <inheritdoc />
        public async Task<BookingDetailDto> UpdateAsync(Guid bookingId, Guid userId, UpdateBookingDto request)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request);

            await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId)
                    ?? throw new KeyNotFoundException("Booking not found.");
                EnsurePlayerOwnsBooking(booking, userId);
                EnsurePending(booking);

                var newFieldId = request.FieldId ?? booking.FieldId;
                var newDate = request.BookingDate ?? booking.BookingDate
                    ?? throw new InvalidOperationException("The booking must have a date before it can be updated.");
                var existingSlotIds = booking.BookingSlots.Select(slot => slot.SlotId).ToHashSet();
                var newSlotIds = request.TimeSlotIds == null
                    ? existingSlotIds.ToList()
                    : NormalizeSlotIds(request.TimeSlotIds);
                var newSlotSet = newSlotIds.ToHashSet();
                var slotsToAdd = newSlotIds.Where(slotId => !existingSlotIds.Contains(slotId)).ToList();
                var slotsToRemove = existingSlotIds.Where(slotId => !newSlotSet.Contains(slotId)).ToList();
                var fieldOrDateChanged = newFieldId != booking.FieldId || newDate != booking.BookingDate;
                var hasBookingChanges = fieldOrDateChanged || slotsToAdd.Count > 0 || slotsToRemove.Count > 0;

                if (!hasBookingChanges)
                    return;

                var slotsToCheck = fieldOrDateChanged ? newSlotIds : slotsToAdd;
                if (slotsToCheck.Count > 0)
                {
                    await _availabilityService.ValidateAvailabilityForBookingAsync(
                        newFieldId,
                        newDate.ToDateTime(TimeOnly.MinValue),
                        slotsToCheck,
                        excludeHoldUserId: userId);
                }

                booking.FieldId = newFieldId;
                booking.BookingDate = newDate;
                await _bookingRepo.UpdateAsync(booking);

                foreach (var slotId in slotsToRemove)
                {
                    await _bookingSlotService.RemoveSlotAsync(booking.Id, slotId);
                }

                if (slotsToAdd.Count > 0)
                    await _bookingSlotService.AddSlotsAsync(booking.Id, slotsToAdd);

                // RULE: Reprice the field through IPricingService and retain existing extra-price snapshots.
                var fieldPrice = await _pricingService.CalculateFieldPriceAsync(newFieldId, newSlotIds);
                booking.TotalPrice = fieldPrice + await _bookingExtraService.CalculateTotalAsync(booking.Id);
                await _bookingRepo.UpdateAsync(booking);
            });

            return await GetBookingDetailAsync(bookingId);
        }

        /// <inheritdoc />
        public async Task<BookingDetailDto> ConfirmAsync(Guid bookingId, Guid ownerId)
        {
            ValidateId(bookingId, nameof(bookingId));

            await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId)
                    ?? throw new KeyNotFoundException("Booking not found.");
                EnsureOwnerAuthorization(booking, ownerId);
                if (booking.Status != BookingStatus.Pending)
                    throw new InvalidOperationException("Only Pending bookings can be confirmed.");

                booking.Status = BookingStatus.Confirmed;
                await _bookingRepo.UpdateAsync(booking);
            });

            await NotifySafelyAsync(
                () => _notificationService.NotifyBookingConfirmedAsync(bookingId),
                "confirmed",
                bookingId);

            return await GetBookingDetailAsync(bookingId);
        }

        /// <inheritdoc />
        public async Task ConfirmAfterPaymentAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId));

            var wasConfirmed = await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId)
                    ?? throw new KeyNotFoundException("Booking not found.");
                if (booking.Status == BookingStatus.Confirmed)
                    return false;
                if (booking.Status != BookingStatus.Pending)
                    throw new InvalidOperationException("Only Pending bookings can be confirmed after payment.");

                booking.Status = BookingStatus.Confirmed;
                await _bookingRepo.UpdateAsync(booking);
                return true;
            });

            if (wasConfirmed)
            {
                await NotifySafelyAsync(
                    () => _notificationService.NotifyBookingConfirmedAsync(bookingId),
                    "confirmed after payment",
                    bookingId);
            }
        }

        /// <inheritdoc />
        public async Task<BookingDetailDto> CompleteAsync(Guid bookingId, Guid ownerId)
        {
            ValidateId(bookingId, nameof(bookingId));

            await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId)
                    ?? throw new KeyNotFoundException("Booking not found.");
                EnsureOwnerAuthorization(booking, ownerId);
                if (booking.Status != BookingStatus.Confirmed)
                    throw new InvalidOperationException("Only Confirmed bookings can be completed.");

                EnsureBookingHasEnded(booking);
                booking.Status = BookingStatus.Completed;
                await _bookingRepo.UpdateAsync(booking);
            });

            await NotifySafelyAsync(
                () => _notificationService.NotifyBookingCompletedAsync(bookingId),
                "completed",
                bookingId);

            return await GetBookingDetailAsync(bookingId);
        }

        /// <inheritdoc />
        public async Task<BookingResponseDto> CheckInAsync(Guid bookingId, Guid ownerId, string checkInCode)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(ownerId, nameof(ownerId));
            ArgumentException.ThrowIfNullOrWhiteSpace(checkInCode);

            var booking = await _bookingRepo.GetByIdAsync(bookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            EnsureOwnerAuthorization(booking, ownerId);
            if (booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException("Only Confirmed bookings can be checked in.");
            if (!string.Equals(booking.CheckInCode, checkInCode, StringComparison.Ordinal))
                throw new InvalidOperationException("The check-in code is invalid.");

            // ASSUMPTION: There is no earliest check-in time; any time before the last slot ends is accepted.
            EnsureBookingHasNotEnded(booking);

            // TEAM-DECISION: CheckedInAt column is proposed for the no-show wave (batch 2).
            return MapToResponseDto(booking);
        }

        private async Task<T> ExecuteSerializableTransactionAsync<T>(Func<Task<T>> operation)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var result = await operation();
                await transaction.CommitAsync();
                return result;
            }
            catch (Exception exception)
            {
                try
                {
                    await transaction.RollbackAsync();
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(rollbackException, "Rollback failed while handling a booking operation failure.");
                }

                if (ContainsSqlServerDeadlock(exception))
                    throw new ConcurrencyConflictException(
                        "The booking operation conflicted with another database transaction. Please retry the request.",
                        exception);

                throw;
            }
        }

        private async Task ExecuteSerializableTransactionAsync(Func<Task> operation)
        {
            await ExecuteSerializableTransactionAsync(async () =>
            {
                await operation();
                return true;
            });
        }

        private async Task NotifySafelyAsync(Func<Task> notification, string eventName, Guid bookingId)
        {
            try
            {
                await notification();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to send the {EventName} notification for booking {BookingId}.", eventName, bookingId);
            }
        }

        private async Task<BookingDetailDto> GetBookingDetailAsync(Guid bookingId)
        {
            var booking = await _bookingRepo.GetByIdAsync(bookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            return MapToDetailDto(booking);
        }

        private static void EnsurePlayerOwnsBooking(Bookings booking, Guid userId)
        {
            if (booking.UserId != userId)
                throw new InvalidOperationException("Only the booking's player can update it.");
        }

        private static void EnsureOwnerAuthorization(Bookings booking, Guid ownerId)
        {
            ValidateId(ownerId, nameof(ownerId));
            if (booking.Field?.SportCenter?.OwnerId != ownerId)
                throw new InvalidOperationException("Only the sport-center owner can perform this operation.");
        }

        private static void EnsurePending(Bookings booking)
        {
            if (booking.Status != BookingStatus.Pending)
                throw new InvalidOperationException("Only Pending bookings can be updated.");
        }

        private static void EnsureBookingHasEnded(Bookings booking)
        {
            // ASSUMPTION: Server-local time matches the sport center's time zone, as assumed by AvailabilityService.
            if (DateTime.Now <= GetBookingEndTime(booking))
                throw new InvalidOperationException("The booking cannot be completed until its last slot has ended.");
        }

        private static void EnsureBookingHasNotEnded(Bookings booking)
        {
            // ASSUMPTION: Server-local time matches the sport center's time zone, as assumed by AvailabilityService.
            if (DateTime.Now > GetBookingEndTime(booking))
                throw new InvalidOperationException("The booking's last slot has already ended.");
        }

        private static DateTime GetBookingEndTime(Bookings booking)
        {
            if (!booking.BookingDate.HasValue)
                throw new InvalidOperationException("The booking must have a date.");

            var endTimes = booking.BookingSlots
                .Where(slot => slot.Slot?.EndTime.HasValue == true)
                .Select(slot => slot.Slot!.EndTime!.Value)
                .ToList();
            if (endTimes.Count == 0)
                throw new InvalidOperationException("The booking has no slot with an end time.");

            return booking.BookingDate.Value.ToDateTime(endTimes.Max());
        }

        // TEAM-DECISION: D19 check-in code is generated in the application at booking creation; uniqueness is not required because validation always uses bookingId together with the code.
        private static string GenerateCheckInCode()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var code = new char[8];
            for (var index = 0; index < code.Length; index++)
                code[index] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];

            return new string(code);
        }

        private static List<Guid> NormalizeSlotIds(IEnumerable<Guid> slotIds)
        {
            var normalized = slotIds.ToList();
            if (normalized.Count == 0)
                throw new ArgumentException("At least one time slot must be provided.", nameof(slotIds));
            if (normalized.Any(id => id == Guid.Empty))
                throw new ArgumentException("Time slot IDs must not contain empty GUIDs.", nameof(slotIds));
            if (normalized.Distinct().Count() != normalized.Count)
                throw new ArgumentException("Time slot IDs must not contain duplicates.", nameof(slotIds));
            return normalized;
        }

        private static List<(Guid ServiceId, int Quantity)> NormalizeServiceQuantities(IEnumerable<Guid> serviceIds)
        {
            if (serviceIds.Any(id => id == Guid.Empty))
                throw new ArgumentException("Service IDs must not contain empty GUIDs.", nameof(serviceIds));

            return serviceIds
                .GroupBy(id => id)
                .Select(group => (ServiceId: group.Key, Quantity: group.Count()))
                .OrderBy(item => item.ServiceId)
                .ToList();
        }

        private static bool ContainsSqlServerDeadlock(Exception exception)
        {
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current is SqlException sqlException && sqlException.Number == 1205)
                    return true;
            }

            return false;
        }

        private static void ValidateId(Guid id, string parameterName)
        {
            if (id == Guid.Empty)
                throw new ArgumentException("ID must not be empty.", parameterName);
        }

        private static BookingResponseDto MapToResponseDto(Bookings booking)
        {
            return new BookingResponseDto
            {
                Id = booking.Id,
                UserId = booking.UserId,
                FieldId = booking.FieldId,
                BookingDate = booking.BookingDate,
                TotalPrice = booking.TotalPrice ?? 0m,
                Status = booking.Status,
                CheckInCode = booking.CheckInCode,
                CreatedAt = booking.CreatedAt ?? DateTime.MinValue,
                CancelledAt = booking.CancelledAt,
                CancellationReason = booking.CancellationReason
            };
        }

        private static BookingDetailDto MapToDetailDto(Bookings booking)
        {
            var response = new BookingDetailDto();
            var baseResponse = MapToResponseDto(booking);
            response.Id = baseResponse.Id;
            response.UserId = baseResponse.UserId;
            response.FieldId = baseResponse.FieldId;
            response.BookingDate = baseResponse.BookingDate;
            response.TotalPrice = baseResponse.TotalPrice;
            response.Status = baseResponse.Status;
            response.CheckInCode = baseResponse.CheckInCode;
            response.CreatedAt = baseResponse.CreatedAt;
            response.CancelledAt = baseResponse.CancelledAt;
            response.CancellationReason = baseResponse.CancellationReason;
            response.BookingSlots = booking.BookingSlots
                .OrderBy(slot => slot.Slot?.StartTime)
                .ThenBy(slot => slot.SlotId)
                .Select(slot => new BookingSlotDto
                {
                    Id = slot.Id,
                    BookingId = slot.BookingId,
                    SlotId = slot.SlotId,
                    StartTime = slot.Slot?.StartTime,
                    EndTime = slot.Slot?.EndTime
                })
                .ToList();
            response.BookingServices = booking.BookingServices
                .OrderBy(service => service.Service?.ServiceName, StringComparer.Ordinal)
                .ThenBy(service => service.ServiceId)
                .Select(service => new BookingServiceDto
                {
                    Id = service.Id,
                    BookingId = service.BookingId,
                    ServiceId = service.ServiceId,
                    ServiceName = service.Service?.ServiceName ?? string.Empty,
                    Quantity = service.Quantity ?? 0,
                    Price = service.Price ?? 0m
                })
                .ToList();
            response.Payments = booking.Payments
                .OrderByDescending(payment => payment.CreatedAt)
                .Select(payment => new PaymentResponseDto
                {
                    Id = payment.Id,
                    BookingId = payment.BookingId,
                    Amount = payment.Amount ?? 0m,
                    PaymentMethod = payment.PaymentMethod,
                    Status = payment.Status ?? PaymentStatus.Pending,
                    PaidAt = payment.PaidAt,
                    CreatedAt = payment.CreatedAt ?? DateTime.MinValue,
                    ExpiresAt = payment.ExpiresAt,
                    GatewayTransactionNo = payment.GatewayTransactionNo,
                    GatewayResponseCode = payment.GatewayResponseCode
                })
                .ToList();
            return response;
        }
    }
}