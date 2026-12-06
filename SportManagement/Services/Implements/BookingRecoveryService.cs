using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Exceptions;
using SportManagement.Services.Interfaces;
using SportManagement.Extensions;

namespace SportManagement.Services.Implements
{
    /// <summary>Implements Smart Booking Recovery: create offers, accept, reject, and expire (Figures 5, 22, 27 and 28).</summary>
    // RULE: State machine of BookingRecoveries.Status: Pending -> OptionsAvailable -> Recovered | Rejected | Expired;
    //   Pending -> Cancelled when no replacement exists.
    // RULE: ExpiresAt is the booking's first slot start in local time, the same clock BookingService uses for slot starts.
    // RULE: Refunds and notifications run after the database transaction commits, as in BookingService.
    // TEAM-DECISION: Recovery refunds are system-initiated (playerId = null), so RefundService auto-approves them (ReviewedBy = NULL).
    public class BookingRecoveryService : IBookingRecoveryService
    {
        private const int MaxReasonLength = 500;
        private const int MaxRefundReasonLength = 450;
        private const string CancellationPrefix = "[Recovery] ";
        private const string OfferClosedMessage = "The recovery offer has expired or is no longer available.";
        private const string OptionUnavailableMessage = "The selected option is no longer available. Please choose another option.";

        private readonly AppDbContext _context;
        private readonly IBookingRecoveryRepository _recoveryRepository;
        private readonly IUserRepository _userRepository;
        private readonly IRecoveryOptionService _recoveryOptionService;
        private readonly IPricingService _pricingService;
        private readonly IAvailabilityService _availabilityService;
        private readonly IRefundService _refundService;
        private readonly INotificationService _notificationService;
        private readonly ILogger<BookingRecoveryService> _logger;

        public BookingRecoveryService(
            AppDbContext context,
            IBookingRecoveryRepository recoveryRepository,
            IUserRepository userRepository,
            IRecoveryOptionService recoveryOptionService,
            IPricingService pricingService,
            IAvailabilityService availabilityService,
            IRefundService refundService,
            INotificationService notificationService,
            ILogger<BookingRecoveryService> logger)
        {
            _context = context;
            _recoveryRepository = recoveryRepository;
            _userRepository = userRepository;
            _recoveryOptionService = recoveryOptionService;
            _pricingService = pricingService;
            _availabilityService = availabilityService;
            _refundService = refundService;
            _notificationService = notificationService;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<RecoveryOptionResponseDto> CreateRecoveryAsync(Guid userId, CreateBookingRecoveryDto request)
        {
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request);
            ValidateId(request.BookingId, nameof(request.BookingId));
            var reason = BuildRecoveryReason(request.Reason, request.Description);

            await RoleGuard.RequireActiveAsync(_userRepository, userId, "Owner",
                "Your account is not approved to manage fields.");

            var booking = await LoadBookingAsync(request.BookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            EnsureOwner(booking, userId);
            EnsureRecoverable(booking);
            var startTime = GetBookingStartTime(booking);

            var outcome = await ExecuteSerializableTransactionAsync(async () =>
            {
                // RULE: The status check inside the transaction must use fresh database values.
                await _context.Entry(booking).ReloadAsync();
                EnsureRecoverable(booking);
                if (await _recoveryRepository.HasActiveRecoveryAsync(booking.Id))
                    throw new InvalidOperationException("The booking already has an active recovery.");

                var recovery = new BookingRecoveries
                {
                    BookingId = booking.Id,
                    Reason = reason,
                    Status = BookingRecoveryStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                };
                await _context.BookingRecoveries.AddAsync(recovery);
                await _context.SaveChangesAsync();

                var options = (await _recoveryOptionService.GenerateOptionsAsync(
                    recovery,
                    new RecoverySearchCriteriaDto { RecoveryId = recovery.Id })).ToList();

                recovery.ExpiresAt = startTime;
                if (options.Count > 0)
                {
                    recovery.Status = BookingRecoveryStatus.OptionsAvailable;
                }
                else
                {
                    // RULE: Without candidates the booking is cancelled and the net paid amount is refunded (Figure 22).
                    recovery.Status = BookingRecoveryStatus.Cancelled;
                    recovery.ResolvedAt = DateTime.UtcNow;
                    CancelBooking(booking, $"No replacement field is available. {reason}");
                }

                await _context.SaveChangesAsync();
                return (RecoveryId: recovery.Id, Options: options);
            });

            if (outcome.Options.Count > 0)
            {
                await NotifySafelyAsync(
                    () => _notificationService.NotifyRecoveryOptionsAvailableAsync(outcome.RecoveryId),
                    "options available",
                    outcome.RecoveryId);
            }
            else
            {
                await RefundSafelyAsync(booking.Id, null, RefundInitiatorType.CourtClosure, reason);
                await NotifySafelyAsync(
                    () => _notificationService.NotifyBookingCancelledAsync(booking.Id),
                    "booking cancelled",
                    outcome.RecoveryId);
            }

            return new RecoveryOptionResponseDto
            {
                RecoveryId = outcome.RecoveryId,
                ExpiresAt = startTime,
                Options = outcome.Options
            };
        }

        /// <inheritdoc />
        public async Task<RecoveryOptionResponseDto?> GetRecoveryOptionsAsync(
            Guid recoveryId,
            Guid userId,
            RecoverySearchCriteriaDto criteria)
        {
            ValidateId(recoveryId, nameof(recoveryId));
            ValidateId(userId, nameof(userId));

            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId);
            if (recovery?.Booking == null || recovery.Booking.UserId != userId)
                return null;

            EnsureOfferOpen(recovery, AppTime.Now);

            criteria ??= new RecoverySearchCriteriaDto();
            if (criteria.RecoveryId != Guid.Empty && criteria.RecoveryId != recoveryId)
                throw new ArgumentException("The search criteria belong to another recovery.", nameof(criteria));
            criteria.RecoveryId = recoveryId;

            var options = await _recoveryOptionService.SearchAsync(recoveryId, criteria);
            return new RecoveryOptionResponseDto
            {
                RecoveryId = recovery.Id,
                ExpiresAt = recovery.ExpiresAt!.Value,
                Options = options.ToList()
            };
        }

        /// <inheritdoc />
        public async Task<RecoveryResultDto> AcceptAsync(Guid userId, AcceptRecoveryDto request)
        {
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request);
            ValidateId(request.RecoveryId, nameof(request.RecoveryId));
            ValidateId(request.SelectedOptionId, nameof(request.SelectedOptionId));

            var recoveryId = request.RecoveryId;
            var optionId = request.SelectedOptionId;

            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId)
                ?? throw new KeyNotFoundException("Recovery not found.");
            var booking = recovery.Booking
                ?? throw new InvalidOperationException("The recovery is not linked to a booking.");
            EnsurePlayer(booking, userId);

            // RULE: Accepting the same option again returns the earlier success instead of an error.
            if (recovery.Status == BookingRecoveryStatus.Recovered
                && recovery.RecoveryOptions.Any(option => option.Id == optionId && option.Status == RecoveryOptionStatus.Selected))
            {
                return Success(recoveryId, booking.Id, optionId, null, "This option has already been accepted.");
            }

            EnsureOfferOpen(recovery, AppTime.Now);
            if (!await _recoveryOptionService.BelongsToRecoveryAsync(recoveryId, optionId))
                throw new KeyNotFoundException("Recovery option not found.");

            if (!await _recoveryOptionService.IsSelectableAsync(recoveryId, optionId))
            {
                await MarkOptionUnavailableAsync(optionId);
                return Failure(recoveryId, booking.Id, optionId, null, OptionUnavailableMessage);
            }

            var difference = await _pricingService.CalculateRecoveryDifferenceAsync(booking.Id, optionId);
            if (difference.Difference > 0m)
            {
                // TEAM-DECISION: Only options at or below the original price are offered. A higher price means the field price
                // changed after the offer was created, so the option is withdrawn instead of charging the player.
                await MarkOptionUnavailableAsync(optionId);
                return Failure(recoveryId, booking.Id, optionId, difference,
                    "The price of the selected option has increased, so it is no longer offered. Please choose another option.");
            }

            bool swapped;
            try
            {
                swapped = await ExecuteSerializableTransactionAsync(async () =>
                {
                    var current = await _context.BookingRecoveries
                        .Include(item => item.Booking)
                        .Include(item => item.RecoveryOptions)
                            .ThenInclude(option => option.RecoveryOptionSlots)
                        .FirstOrDefaultAsync(item => item.Id == recoveryId)
                        ?? throw new KeyNotFoundException("Recovery not found.");
                    await ReloadAsync(current);
                    var currentBooking = current.Booking
                        ?? throw new InvalidOperationException("The recovery is not linked to a booking.");

                    EnsurePlayer(currentBooking, userId);
                    EnsureOfferOpen(current, AppTime.Now);
                    if (currentBooking.Status != BookingStatus.Confirmed)
                        throw new InvalidOperationException("Only a Confirmed booking can be recovered.");

                    var option = current.RecoveryOptions.FirstOrDefault(item => item.Id == optionId)
                        ?? throw new KeyNotFoundException("Recovery option not found.");
                    if (option.Status != RecoveryOptionStatus.Available || !option.BookingDate.HasValue)
                        return false;

                    // RULE: Add-on services belong to one sport center, so a booking with services only moves within its center.
                    // Options are generated that way; this also blocks offers created before the rule existed.
                    var centers = await _context.Fields
                        .AsNoTracking()
                        .Where(field => field.Id == currentBooking.FieldId || field.Id == option.FieldId)
                        .Select(field => new { field.Id, field.SportCenterId })
                        .ToListAsync();
                    var movesCenter = centers.Select(item => item.SportCenterId).Distinct().Count() > 1;
                    var bookedServiceIds = await _context.BookingServices
                        .AsNoTracking()
                        .Where(item => item.BookingId == currentBooking.Id)
                        .Select(item => item.ServiceId)
                        .Distinct()
                        .ToListAsync();
                    if (movesCenter && bookedServiceIds.Count > 0)
                        throw new InvalidOperationException("This booking has add-on services, so it can only move to a field of the same sport center.");

                    // FIXED: The owner may have changed which services the replacement field offers after the offer was made.
                    if (bookedServiceIds.Count > 0)
                    {
                        var offeredCount = await _context.FieldServices
                            .AsNoTracking()
                            .CountAsync(link => link.FieldId == option.FieldId && bookedServiceIds.Contains(link.ServiceId));
                        if (offeredCount != bookedServiceIds.Count)
                            throw new InvalidOperationException("The replacement field no longer offers every add-on service of this booking. Choose another option.");
                    }

                    // RULE: Re-check the replacement slots inside the transaction; the slot may have just been taken (Figure 27).
                    var slotIds = option.RecoveryOptionSlots.Select(slot => slot.SlotId).Distinct().ToList();
                    var stillAvailable = await _availabilityService.AreSlotsAvailableAsync(
                        option.FieldId,
                        option.BookingDate.Value.ToDateTime(TimeOnly.MinValue),
                        slotIds);
                    if (!stillAvailable)
                        return false;

                    // RULE: The swap changes only FieldId and TotalPrice; BookingSlots stay the same (Figure 27).
                    currentBooking.FieldId = option.FieldId;
                    currentBooking.TotalPrice = Math.Max(0m, RoundMoney(currentBooking.TotalPrice + difference.Difference));

                    option.Status = RecoveryOptionStatus.Selected;
                    foreach (var other in current.RecoveryOptions.Where(item =>
                                 item.Id != optionId && item.Status == RecoveryOptionStatus.Available))
                    {
                        other.Status = RecoveryOptionStatus.Rejected;
                    }

                    current.Status = BookingRecoveryStatus.Recovered;
                    current.ResolvedAt = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                    return true;
                });
            }
            catch (DbUpdateException exception)
            {
                _logger.LogWarning(exception, "The swap for recovery {RecoveryId} was rolled back.", recoveryId);
                swapped = false;
            }

            if (!swapped)
            {
                _context.ChangeTracker.Clear();
                await MarkOptionUnavailableAsync(optionId);
                return Failure(recoveryId, booking.Id, optionId, difference, OptionUnavailableMessage);
            }

            var message = "The booking has been moved to the replacement field.";
            if (difference.Difference < 0m)
            {
                var refundWarning = await RefundSafelyAsync(
                    booking.Id,
                    -difference.Difference,
                    RefundInitiatorType.Recovery,
                    "Recovery price difference");
                message = refundWarning
                    ?? "The booking has been moved to the replacement field and the price difference refund has been requested.";
            }

            await NotifySafelyAsync(
                () => _notificationService.NotifyRecoveryAcceptedAsync(recoveryId),
                "accepted",
                recoveryId);

            return Success(recoveryId, booking.Id, optionId, difference, message);
        }

        /// <inheritdoc />
        public async Task<RecoveryResultDto> RejectAsync(Guid userId, RejectRecoveryDto request)
        {
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request);
            ValidateId(request.RecoveryId, nameof(request.RecoveryId));

            var playerReason = request.Reason?.Trim();
            if (playerReason?.Length > MaxReasonLength)
                throw new ArgumentException($"The reason cannot exceed {MaxReasonLength} characters.", nameof(request));

            var recoveryId = request.RecoveryId;
            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId)
                ?? throw new KeyNotFoundException("Recovery not found.");
            var booking = recovery.Booking
                ?? throw new InvalidOperationException("The recovery is not linked to a booking.");
            EnsurePlayer(booking, userId);
            EnsureOfferOpen(recovery, AppTime.Now);

            var cancellationReason = string.IsNullOrEmpty(playerReason)
                ? "The player rejected the recovery options."
                : $"The player rejected the recovery options. {playerReason}";

            await ExecuteSerializableTransactionAsync(async () =>
            {
                var current = await _context.BookingRecoveries
                    .Include(item => item.Booking)
                    .Include(item => item.RecoveryOptions)
                    .FirstOrDefaultAsync(item => item.Id == recoveryId)
                    ?? throw new KeyNotFoundException("Recovery not found.");
                await ReloadAsync(current);
                EnsurePlayer(current.Booking!, userId);
                EnsureOfferOpen(current, AppTime.Now);

                current.Status = BookingRecoveryStatus.Rejected;
                current.ResolvedAt = DateTime.UtcNow;
                foreach (var option in current.RecoveryOptions.Where(item => item.Status == RecoveryOptionStatus.Available))
                    option.Status = RecoveryOptionStatus.Rejected;

                CancelBooking(current.Booking!, cancellationReason);
                await _context.SaveChangesAsync();
            });

            var refundWarning = await RefundSafelyAsync(booking.Id, null, RefundInitiatorType.Recovery, cancellationReason);
            await NotifySafelyAsync(
                () => _notificationService.NotifyRecoveryRejectedAsync(recoveryId),
                "rejected",
                recoveryId);

            return Success(recoveryId, booking.Id, null, null,
                refundWarning ?? "The recovery options were rejected, the booking was cancelled, and the refund has been requested.");
        }

        /// <inheritdoc />
        public async Task<BookingRecoveries?> GetByIdAsync(Guid recoveryId, Guid userId)
        {
            ValidateId(recoveryId, nameof(recoveryId));
            ValidateId(userId, nameof(userId));

            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId);
            if (recovery?.Booking == null)
                return null;
            if (recovery.Booking.UserId == userId)
                return recovery;

            var ownerId = await _context.Fields
                .AsNoTracking()
                .Where(field => field.Id == recovery.Booking.FieldId)
                .Select(field => (Guid?)field.SportCenter!.OwnerId)
                .FirstOrDefaultAsync();
            return ownerId == userId ? recovery : null;
        }

        /// <inheritdoc />
        public async Task ExpireRecoveriesAsync(DateTime currentTime)
        {
            var overdueIds = (await _recoveryRepository.GetExpiredAsync(currentTime))
                .Select(recovery => recovery.Id)
                .ToList();
            _context.ChangeTracker.Clear();

            var processed = 0;
            foreach (var recoveryId in overdueIds)
            {
                try
                {
                    if (await ExpireRecoveryAsync(recoveryId, currentTime))
                        processed++;
                }
                catch (Exception exception)
                {
                    // RULE: One failing recovery must not stop the job from processing the others.
                    _logger.LogError(exception, "Failed to expire booking recovery {RecoveryId}.", recoveryId);
                    _context.ChangeTracker.Clear();
                }
            }

            _logger.LogInformation(
                "Recovery expiry processed {Processed} of {Total} overdue offers.",
                processed,
                overdueIds.Count);
        }

        /// <inheritdoc />
        public Task<bool> HasActiveRecoveryAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId));
            return _recoveryRepository.HasActiveRecoveryAsync(bookingId);
        }

        private async Task<bool> ExpireRecoveryAsync(Guid recoveryId, DateTime currentTime)
        {
            var (expired, bookingId) = await ExecuteSerializableTransactionAsync<(bool Expired, Guid? BookingId)>(async () =>
            {
                var recovery = await _context.BookingRecoveries
                    .Include(item => item.Booking)
                    .FirstOrDefaultAsync(item => item.Id == recoveryId);
                if (recovery?.Booking == null)
                    return (false, (Guid?)null);
                await ReloadAsync(recovery);

                var isActive = recovery.Status == BookingRecoveryStatus.Pending
                    || recovery.Status == BookingRecoveryStatus.OptionsAvailable;
                if (!isActive || !recovery.ExpiresAt.HasValue || recovery.ExpiresAt.Value > currentTime)
                    return (false, null);

                // RULE: Only a booking that is still Confirmed is cancelled and refunded here. A booking that was already
                // cancelled or completed another way has had its own refund, so the offer is only closed.
                var cancelsBooking = recovery.Booking.Status == BookingStatus.Confirmed;

                recovery.Status = BookingRecoveryStatus.Expired;
                recovery.ResolvedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                await _recoveryOptionService.ExpireOptionsAsync(recovery.Id, currentTime);
                if (!cancelsBooking)
                    return (true, null);

                CancelBooking(recovery.Booking, "The recovery offer expired before a replacement was selected.");
                await _context.SaveChangesAsync();
                return (true, (Guid?)recovery.Booking.Id);
            });

            if (!expired)
                return false;
            if (!bookingId.HasValue)
            {
                _logger.LogInformation(
                    "Recovery {RecoveryId} expired after its booking had already left the Confirmed status; no refund was created.",
                    recoveryId);
                return true;
            }

            await RefundSafelyAsync(
                bookingId.Value,
                null,
                RefundInitiatorType.Recovery,
                "The recovery offer expired before a replacement was selected.");
            await NotifySafelyAsync(
                () => _notificationService.NotifyRecoveryExpiredAsync(recoveryId),
                "expired",
                recoveryId);
            return true;
        }

        private async Task<Bookings?> LoadBookingAsync(Guid bookingId)
        {
            return await _context.Bookings
                .Include(booking => booking.Field)
                    .ThenInclude(field => field!.SportCenter)
                .Include(booking => booking.BookingSlots)
                    .ThenInclude(slot => slot.Slot)
                .FirstOrDefaultAsync(booking => booking.Id == bookingId);
        }

        private async Task ReloadAsync(BookingRecoveries recovery)
        {
            await _context.Entry(recovery).ReloadAsync();
            if (recovery.Booking != null)
                await _context.Entry(recovery.Booking).ReloadAsync();
            foreach (var option in recovery.RecoveryOptions)
                await _context.Entry(option).ReloadAsync();
        }

        private async Task MarkOptionUnavailableAsync(Guid optionId)
        {
            try
            {
                await _context.RecoveryOptions
                    .Where(option => option.Id == optionId && option.Status == RecoveryOptionStatus.Available)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(option => option.Status, RecoveryOptionStatus.Unavailable));
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Could not mark recovery option {OptionId} as Unavailable.", optionId);
            }
        }

        /// <returns>A message for the player when the refund must be retried manually; otherwise null.</returns>
        private async Task<string?> RefundSafelyAsync(
            Guid bookingId,
            decimal? amount,
            RefundInitiatorType initiatorType,
            string reason)
        {
            try
            {
                var netPaid = await _refundService.GetNetPaidAsync(bookingId);
                if (netPaid <= 0m)
                    return null;

                if (amount.HasValue)
                {
                    // TEAM-DECISION: D23 refunds whole VND only; a difference below 1 VND is not refunded.
                    amount = decimal.Floor(Math.Min(amount.Value, netPaid));
                    if (amount.Value <= 0m)
                        return null;
                }

                await _refundService.CreateAsync(null, new CreateRefundRequestDto
                {
                    BookingId = bookingId,
                    InitiatorType = initiatorType,
                    Reason = reason.Length > MaxRefundReasonLength ? reason[..MaxRefundReasonLength] : reason,
                    Amount = amount
                });
                return null;
            }
            catch (Exception exception)
            {
                // RULE: The booking change is already committed; a failed refund is kept for manual retry (Figure 25).
                _logger.LogCritical(exception, "The recovery refund for booking {BookingId} failed and must be retried.", bookingId);
                return "The booking was updated, but the refund could not be completed and will be handled manually.";
            }
        }

        private async Task NotifySafelyAsync(Func<Task> notification, string eventName, Guid recoveryId)
        {
            try
            {
                await notification();
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "The recovery {EventName} notification failed for recovery {RecoveryId}.", eventName, recoveryId);
            }
        }

        private static void CancelBooking(Bookings booking, string reason)
        {
            if (booking.Status != BookingStatus.Confirmed && booking.Status != BookingStatus.Pending)
                return;

            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = DateTime.UtcNow;
            booking.CancellationReason = CancellationPrefix + reason;
        }

        private static void EnsureOwner(Bookings booking, Guid ownerId)
        {
            if (booking.Field?.SportCenter?.OwnerId != ownerId)
                throw new InvalidOperationException("Only the sport-center owner can perform this operation.");
        }

        private static void EnsurePlayer(Bookings booking, Guid userId)
        {
            if (booking.UserId != userId)
                throw new InvalidOperationException("Only the booking's player can perform this operation.");
        }

        private static void EnsureRecoverable(Bookings booking)
        {
            // RULE: Detect Affected Bookings covers only future Confirmed bookings (Figure 5).
            if (booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException("Only a Confirmed booking can be recovered.");
            if (AppTime.Now >= GetBookingStartTime(booking))
                throw new InvalidOperationException("A booking that has already started cannot be recovered.");
        }

        private static void EnsureOfferOpen(BookingRecoveries recovery, DateTime now)
        {
            // RULE: An offer is open only while its booking is still Confirmed. A booking cancelled another way
            // (for example by the player through POST /api/bookings/{id}/cancel) has already been refunded, so
            // accepting or rejecting the offer must not move or refund it a second time.
            if (recovery.Status != BookingRecoveryStatus.OptionsAvailable
                || !recovery.ExpiresAt.HasValue
                || recovery.ExpiresAt.Value <= now
                || (recovery.Booking != null && recovery.Booking.Status != BookingStatus.Confirmed))
            {
                throw new InvalidOperationException(OfferClosedMessage);
            }
        }

        private static DateTime GetBookingStartTime(Bookings booking)
        {
            if (!booking.BookingDate.HasValue)
                throw new InvalidOperationException("The booking must have a date.");

            var startTimes = booking.BookingSlots
                .Where(slot => slot.Slot?.StartTime.HasValue == true)
                .Select(slot => slot.Slot!.StartTime!.Value)
                .ToList();
            if (startTimes.Count == 0)
                throw new InvalidOperationException("The booking must have at least one slot with a start time.");

            return booking.BookingDate.Value.ToDateTime(startTimes.Min());
        }

        private static string BuildRecoveryReason(string? reason, string? description)
        {
            var normalizedReason = reason?.Trim() ?? string.Empty;
            if (normalizedReason.Length == 0 || normalizedReason.Length > MaxReasonLength)
                throw new ArgumentException(
                    $"The closure reason must contain between 1 and {MaxReasonLength} characters.",
                    nameof(reason));

            var normalizedDescription = description?.Trim();
            if (normalizedDescription?.Length > MaxReasonLength)
                throw new ArgumentException(
                    $"The description cannot exceed {MaxReasonLength} characters.",
                    nameof(description));

            // ASSUMPTION: BookingRecoveries has no Description column, so the description is appended to Reason.
            return string.IsNullOrEmpty(normalizedDescription)
                ? normalizedReason
                : $"{normalizedReason} - {normalizedDescription}";
        }

        private static RecoveryResultDto Success(
            Guid recoveryId, Guid? bookingId, Guid? optionId, RecoveryPriceDifferenceDto? difference, string message)
        {
            return new RecoveryResultDto
            {
                IsSuccess = true,
                RecoveryId = recoveryId,
                BookingId = bookingId,
                SelectedOptionId = optionId,
                PriceDifference = difference,
                Message = message
            };
        }

        private static RecoveryResultDto Failure(
            Guid recoveryId, Guid? bookingId, Guid? optionId, RecoveryPriceDifferenceDto? difference, string message)
        {
            return new RecoveryResultDto
            {
                IsSuccess = false,
                RecoveryId = recoveryId,
                BookingId = bookingId,
                SelectedOptionId = optionId,
                PriceDifference = difference,
                Message = message
            };
        }

        private static decimal RoundMoney(decimal amount)
        {
            return Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        }

        private static void ValidateId(Guid id, string parameterName)
        {
            if (id == Guid.Empty)
                throw new ArgumentException("The identifier must not be empty.", parameterName);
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
                    _logger.LogError(rollbackException, "Rollback failed while handling a recovery operation failure.");
                }

                if (ContainsSqlServerDeadlock(exception))
                    throw new ConcurrencyConflictException(
                        "The recovery operation conflicted with another database transaction. Please retry the request.",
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

        private static bool ContainsSqlServerDeadlock(Exception exception)
        {
            for (var current = exception; current != null; current = current.InnerException)
            {
                if (current is SqlException sqlException && sqlException.Number == 1205)
                    return true;
            }

            return false;
        }
    }
}
