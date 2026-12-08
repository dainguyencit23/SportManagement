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
    public class BookingRecoveryService : IBookingRecoveryService
    {
        private const int MaxReasonLength = 500;
        private const int MaxRefundReasonLength = 450;
        private const string CancellationPrefix = "[Recovery] ";
        private const string OfferClosedMessage = "Recovery offer has expired or is no longer available";
        private const string OptionUnavailableMessage = "Selected option is no longer available. Please choose another option";
        private readonly AppDbContext _context;
        private readonly IBookingRecoveryRepository _recoveryRepository;
        private readonly IUserRepository _userRepository;
        private readonly IRecoveryOptionService _recoveryOptionService;
        private readonly IPricingService _pricingService;
        private readonly IAvailabilityService _availabilityService;
        private readonly IRefundService _refundService;
        private readonly INotificationService _notificationService;
        private readonly ILogger<BookingRecoveryService> _logger;

        public BookingRecoveryService(AppDbContext context, IBookingRecoveryRepository recoveryRepository, IUserRepository userRepository, IRecoveryOptionService recoveryOptionService, IPricingService pricingService, IAvailabilityService availabilityService, IRefundService refundService, INotificationService notificationService, ILogger<BookingRecoveryService> logger)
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

        public async Task<RecoveryOptionResponseDto> CreateRecoveryAsync(Guid userId, CreateBookingRecoveryDto request)
        {
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request);
            ValidateId(request.BookingId, nameof(request.BookingId));
            var reason = BuildRecoveryReason(request.Reason, request.Description);
            await RoleGuard.RequireActiveAsync(_userRepository, userId, "Owner", "Your account is not approved to manage fields");
            var booking = await LoadBookingAsync(request.BookingId) ?? throw new KeyNotFoundException("Booking not found");
            EnsureOwner(booking, userId);
            EnsureRecoverable(booking);
            var startTime = GetBookingStartTime(booking);
            var outcome = await ExecuteSerializableTransactionAsync(async () =>
            {
                await _context.Entry(booking).ReloadAsync();
                EnsureRecoverable(booking);
                if (await _recoveryRepository.HasActiveRecoveryAsync(booking.Id))
                    throw new InvalidOperationException("Booking already has active recovery");
                var recovery = new BookingRecoveries
                {
                    BookingId = booking.Id,
                    Reason = reason,
                    Status = BookingRecoveryStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                };
                await _context.BookingRecoveries.AddAsync(recovery);
                await _context.SaveChangesAsync();
                var options = (await _recoveryOptionService.GenerateOptionsAsync(recovery, new RecoverySearchCriteriaDto { RecoveryId = recovery.Id })).ToList();
                recovery.ExpiresAt = startTime;
                if (options.Count > 0)
                {
                    recovery.Status = BookingRecoveryStatus.OptionsAvailable;
                }
                else
                {
                    recovery.Status = BookingRecoveryStatus.Cancelled;
                    recovery.ResolvedAt = DateTime.UtcNow;
                    CancelBooking(booking, $"No replacement field is available {reason}");
                }
                await _context.SaveChangesAsync();
                return (RecoveryId: recovery.Id, Options: options);
            });
            if (outcome.Options.Count > 0)
            {
                await NotifySafelyAsync(() => _notificationService.NotifyRecoveryOptionsAvailableAsync(outcome.RecoveryId), "options available", outcome.RecoveryId);
            }
            else
            {
                var refundAmount = await GetFullRefundAmountSafelyAsync(booking.Id);
                await RefundSafelyAsync(booking.Id, null, RefundInitiatorType.CourtClosure, reason, $"recovery-cancel:{booking.Id:N}");
                await NotifySafelyAsync(() => _notificationService.NotifyBookingCancelledAsync(booking.Id, refundAmount), "booking cancelled", outcome.RecoveryId);
            }
            return new RecoveryOptionResponseDto
            {
                RecoveryId = outcome.RecoveryId,
                BookingId = booking.Id,
                Reason = reason,
                Status = outcome.Options.Count > 0 ? BookingRecoveryStatus.OptionsAvailable : BookingRecoveryStatus.Cancelled,
                ExpiresAt = startTime,
                Options = outcome.Options
            };
        }

        public async Task<RecoveryOptionResponseDto?> GetRecoveryOptionsAsync(Guid recoveryId, Guid userId, RecoverySearchCriteriaDto criteria)
        {
            ValidateId(recoveryId, nameof(recoveryId));
            ValidateId(userId, nameof(userId));
            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId);
            if (recovery?.Booking == null || recovery.Booking.UserId != userId)
                return null;
            EnsureOfferOpen(recovery, AppTime.Now);
            criteria ??= new RecoverySearchCriteriaDto();
            if (criteria.RecoveryId != Guid.Empty && criteria.RecoveryId != recoveryId)
                throw new ArgumentException("Search criteria belong to another recovery", nameof(criteria));
            criteria.RecoveryId = recoveryId;
            var options = await _recoveryOptionService.SearchAsync(recoveryId, criteria);
            return new RecoveryOptionResponseDto
            {
                RecoveryId = recovery.Id,
                BookingId = recovery.BookingId,
                Reason = recovery.Reason,
                Status = recovery.Status,
                ExpiresAt = recovery.ExpiresAt!.Value,
                Options = options.ToList()
            };
        }

        public async Task<RecoveryResultDto> AcceptAsync(Guid userId, AcceptRecoveryDto request)
        {
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request);
            ValidateId(request.RecoveryId, nameof(request.RecoveryId));
            ValidateId(request.SelectedOptionId, nameof(request.SelectedOptionId));
            var recoveryId = request.RecoveryId;
            var optionId = request.SelectedOptionId;
            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId) ?? throw new KeyNotFoundException("Recovery not found");
            var booking = recovery.Booking ?? throw new InvalidOperationException("Recovery is not linked to a booking");
            EnsurePlayer(booking, userId);
            if (recovery.Status == BookingRecoveryStatus.Recovered && recovery.RecoveryOptions.Any(option => option.Id == optionId && option.Status == RecoveryOptionStatus.Selected))
            {
                return Success(recoveryId, booking.Id, optionId, null, "Option has already been accepted");
            }
            EnsureOfferOpen(recovery, AppTime.Now);
            if (!await _recoveryOptionService.BelongsToRecoveryAsync(recoveryId, optionId))
                throw new KeyNotFoundException("Recovery option not found");
            if (!await _recoveryOptionService.IsSelectableAsync(recoveryId, optionId))
            {
                await MarkOptionUnavailableAsync(optionId);
                return Failure(recoveryId, booking.Id, optionId, null, OptionUnavailableMessage);
            }
            var difference = await _pricingService.CalculateRecoveryDifferenceAsync(booking.Id, optionId);
            if (difference.Difference > 0m)
            {
                await MarkOptionUnavailableAsync(optionId);
                return Failure(recoveryId, booking.Id, optionId, difference, "Price of the selected option has increased, so it is no longer offered. Please choose another option");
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
                        ?? throw new KeyNotFoundException("Recovery not found");
                    await ReloadAsync(current);
                    var currentBooking = current.Booking ?? throw new InvalidOperationException("Recovery is not linked to a booking");
                    EnsurePlayer(currentBooking, userId);
                    EnsureOfferOpen(current, AppTime.Now);
                    if (currentBooking.Status != BookingStatus.Confirmed)
                        throw new InvalidOperationException("Only confirmed booking can be recovered");
                    var option = current.RecoveryOptions.FirstOrDefault(item => item.Id == optionId) ?? throw new KeyNotFoundException("Recovery option not found");
                    if (option.Status != RecoveryOptionStatus.Available || !option.BookingDate.HasValue)
                        return false;
                    var centers = await _context.Fields
                        .AsNoTracking()
                        .Where(field => field.Id == currentBooking.FieldId || field.Id == option.FieldId)
                        .Select(field => new { field.Id, field.SportCenterId, field.FieldType })
                        .ToListAsync();
                    var currentType = centers.FirstOrDefault(item => item.Id == currentBooking.FieldId)?.FieldType?.Trim();
                    var optionType = centers.FirstOrDefault(item => item.Id == option.FieldId)?.FieldType?.Trim();
                    if (!string.Equals(currentType, optionType, StringComparison.OrdinalIgnoreCase))
                        return false;
                    var movesCenter = centers.Select(item => item.SportCenterId).Distinct().Count() > 1;
                    var bookedServiceIds = await _context.BookingServices
                        .AsNoTracking()
                        .Where(item => item.BookingId == currentBooking.Id)
                        .Select(item => item.ServiceId)
                        .Distinct()
                        .ToListAsync();
                    if (movesCenter && bookedServiceIds.Count > 0)
                        throw new InvalidOperationException("Booking has add-on services, so it can only move to a field of the same sport center");
                    if (bookedServiceIds.Count > 0)
                    {
                        var offeredCount = await _context.FieldServices
                            .AsNoTracking()
                            .CountAsync(link => link.FieldId == option.FieldId && bookedServiceIds.Contains(link.ServiceId));
                        if (offeredCount != bookedServiceIds.Count)
                            throw new InvalidOperationException("Replacement field no longer offers every add-on service of this booking. Choose another option");
                    }
                    var slotIds = option.RecoveryOptionSlots.Select(slot => slot.SlotId).Distinct().ToList();
                    var stillAvailable = await _availabilityService.AreSlotsAvailableAsync(option.FieldId, option.BookingDate.Value.ToDateTime(TimeOnly.MinValue), slotIds); if (!stillAvailable)
                        return false;
                    currentBooking.FieldId = option.FieldId;
                    currentBooking.TotalPrice = Math.Max(0m, RoundMoney(currentBooking.TotalPrice + difference.Difference));
                    option.Status = RecoveryOptionStatus.Selected;
                    foreach (var other in current.RecoveryOptions.Where(item => item.Id != optionId && item.Status == RecoveryOptionStatus.Available))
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
                _logger.LogWarning(exception, "Swap for recovery {RecoveryId} was rolled back", recoveryId);
                swapped = false;
            }
            if (!swapped)
            {
                _context.ChangeTracker.Clear();
                await MarkOptionUnavailableAsync(optionId);
                return Failure(recoveryId, booking.Id, optionId, difference, OptionUnavailableMessage);
            }
            var message = "Booking has been moved to the replacement field";
            bool? refundCompleted = null;
            if (difference.Difference < 0m && booking.PaidAtVenue)
            {
                message = $"Booking has been moved to the replacement field. This booking is paid at the venue, so the price difference of {-difference.Difference:#,0} VND is settled at the sport center";
            }
            else if (difference.Difference < 0m)
            {
                var refundWarning = await RefundSafelyAsync(booking.Id, -difference.Difference, RefundInitiatorType.Recovery, "Recovery price difference", $"recovery-cheaper:{recoveryId:N}:{optionId:N}");
                refundCompleted = refundWarning == null;
                message = refundWarning ?? "Booking has been moved to the replacement field and the price difference refund has been requested";
            }
            await NotifySafelyAsync(() => _notificationService.NotifyRecoveryAcceptedAsync(recoveryId), "accepted", recoveryId);
            var accepted = Success(recoveryId, booking.Id, optionId, difference, message);
            accepted.RefundCompleted = refundCompleted;
            return accepted;
        }
        public async Task<RecoveryResultDto> RejectAsync(Guid userId, RejectRecoveryDto request)
        {
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request);
            ValidateId(request.RecoveryId, nameof(request.RecoveryId));
            var playerReason = request.Reason?.Trim();
            if (playerReason?.Length > MaxReasonLength)
                throw new ArgumentException($"The reason cannot exceed {MaxReasonLength} characters", nameof(request));
            var recoveryId = request.RecoveryId;
            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId) ?? throw new KeyNotFoundException("Recovery not found");
            var booking = recovery.Booking ?? throw new InvalidOperationException("Recovery is not linked to a booking");
            EnsurePlayer(booking, userId);
            EnsureOfferOpen(recovery, AppTime.Now);
            var cancellationReason = string.IsNullOrEmpty(playerReason) ? "The player rejected the recovery options" : $"The player rejected the recovery options {playerReason}";
            await ExecuteSerializableTransactionAsync(async () =>
            {
                var current = await _context.BookingRecoveries
                    .Include(item => item.Booking)
                    .Include(item => item.RecoveryOptions)
                    .FirstOrDefaultAsync(item => item.Id == recoveryId)
                    ?? throw new KeyNotFoundException("Recovery not found");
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
            var refundAmount = await GetFullRefundAmountSafelyAsync(booking.Id);
            var refundWarning = await RefundSafelyAsync(booking.Id, null, RefundInitiatorType.Recovery, cancellationReason, $"recovery-cancel:{booking.Id:N}");
            await NotifySafelyAsync(() => _notificationService.NotifyRecoveryRejectedAsync(recoveryId, refundAmount), "rejected", recoveryId);
            var rejected = Success(recoveryId, booking.Id, null, null, refundWarning ?? "Recovery options were rejected, the booking was cancelled, and the refund has been requested");
            if (refundAmount > 0m)
                rejected.RefundCompleted = refundWarning == null;
            return rejected;
        }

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
                    _logger.LogError(exception, "Failed to expire booking recovery {RecoveryId}", recoveryId);
                    _context.ChangeTracker.Clear();
                }
            }
            _logger.LogInformation("Recovery expiry processed {Processed} of {Total} overdue offers", processed, overdueIds.Count);
        }

        public Task<bool> HasActiveRecoveryAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId));
            return _recoveryRepository.HasActiveRecoveryAsync(bookingId);
        }

        public async Task<int> RetryMissingRefundsAsync(DateTime sinceUtc)
        {
            var bookingIds = await _context.Bookings
                .AsNoTracking()
                .Where(booking => booking.Status == BookingStatus.Cancelled
                    && booking.CancelledAt >= sinceUtc
                    && booking.CancellationReason != null
                    && booking.CancellationReason.StartsWith(CancellationPrefix)
                    && booking.Payments.Any(payment => payment.Status == PaymentStatus.Succeeded
                        && payment.PaymentMethod == PaymentMethod.VNPay)
                    && !_context.Refunds.Any(refund => refund.Payment!.BookingId == booking.Id
                        && refund.IdempotencyKey != null
                        && refund.IdempotencyKey.StartsWith("recovery-cancel:")))
                .OrderByDescending(booking => booking.CancelledAt)
                .Select(booking => booking.Id)
                .Take(50)
                .ToListAsync();
            var created = 0;
            foreach (var bookingId in bookingIds)
            {
                var key = $"recovery-cancel:{bookingId:N}";
                if (await _refundService.GetNetPaidAsync(bookingId) <= 0m)
                    continue;
                if (await RefundSafelyAsync(bookingId, null, RefundInitiatorType.Recovery,
                        "Refund for booking cancelled by booking recovery", key) == null)
                    created++;
            }
            return created;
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
                var isActive = recovery.Status == BookingRecoveryStatus.Pending || recovery.Status == BookingRecoveryStatus.OptionsAvailable;
                if (!isActive || !recovery.ExpiresAt.HasValue || recovery.ExpiresAt.Value > currentTime)
                    return (false, null);
                var cancelsBooking = recovery.Booking.Status == BookingStatus.Confirmed;
                recovery.Status = BookingRecoveryStatus.Expired;
                recovery.ResolvedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                await _recoveryOptionService.ExpireOptionsAsync(recovery.Id, currentTime);
                if (!cancelsBooking)
                    return (true, null);
                CancelBooking(recovery.Booking, "Recovery offer expired before replacement was selected");
                await _context.SaveChangesAsync();
                return (true, (Guid?)recovery.Booking.Id);
            });
            if (!expired)
                return false;
            if (!bookingId.HasValue)
            {
                _logger.LogInformation("Recovery {RecoveryId} expired after its booking had already left the Confirmed status; no refund was created", recoveryId);
                return true;
            }
            var refundAmount = await GetFullRefundAmountSafelyAsync(bookingId.Value);
            await RefundSafelyAsync(bookingId.Value, null, RefundInitiatorType.Recovery, "Recovery offer expired before replacement was selected", $"recovery-cancel:{bookingId.Value:N}");
            await NotifySafelyAsync(() => _notificationService.NotifyRecoveryExpiredAsync(recoveryId, refundAmount), "expired", recoveryId);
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
                _logger.LogWarning(exception, "Could not mark recovery option {OptionId} as unavailable", optionId);
            }
        }

        private async Task<decimal?> GetFullRefundAmountSafelyAsync(Guid bookingId)
        {
            try
            {
                return decimal.Floor(Math.Max(await _refundService.GetNetPaidAsync(bookingId), 0m));
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Could not read the refund amount of booking {BookingId}", bookingId);
                return null;
            }
        }

        private async Task<string?> RefundSafelyAsync(Guid bookingId, decimal? amount, RefundInitiatorType initiatorType, string reason, string idempotencyKey)
        {
            try
            {
                var netPaid = await _refundService.GetNetPaidAsync(bookingId);
                if (netPaid <= 0m)
                    return null;
                var refundAmount = decimal.Floor(amount.HasValue ? Math.Min(amount.Value, netPaid) : netPaid);
                if (refundAmount <= 0m)
                    return null;
                var refundReason = reason.Length > MaxRefundReasonLength ? reason[..MaxRefundReasonLength] : reason;
                var completed = await _refundService.CreateRecoveryRefundAsync(bookingId, refundAmount, refundReason, idempotencyKey);
                if (!completed)
                    _logger.LogWarning("Recovery refund {IdempotencyKey} for booking {BookingId} ({InitiatorType}) is not completed yet", idempotencyKey, bookingId, initiatorType);
                return completed ? null : "Booking was updated; Refund was created and is still being processed";
            }
            catch (Exception exception)
            {
                _logger.LogCritical(exception, "Recovery refund for booking {BookingId} failed and must be retried", bookingId);
                return "Booking was updated, but the refund could not be completed and will be handled manually";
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
                _logger.LogWarning(exception, "Recovery {EventName} notification failed for recovery {RecoveryId}", eventName, recoveryId);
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
                throw new UnauthorizedAccessException("Only sportcenter owner can perform this operation");
        }

        private static void EnsurePlayer(Bookings booking, Guid userId)
        {
            if (booking.UserId != userId)
                throw new InvalidOperationException("Only the booking's player can perform this operation");
        }

        private static void EnsureRecoverable(Bookings booking)
        {
            if (booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException("Only confirmed booking can be recovered");
            if (AppTime.Now >= GetBookingStartTime(booking))
                throw new InvalidOperationException("Booking that has already started cannot be recovered");
        }

        private static void EnsureOfferOpen(BookingRecoveries recovery, DateTime now)
        {
            if (recovery.Status != BookingRecoveryStatus.OptionsAvailable || !recovery.ExpiresAt.HasValue || recovery.ExpiresAt.Value <= now || (recovery.Booking != null && recovery.Booking.Status != BookingStatus.Confirmed))
            {
                throw new InvalidOperationException(OfferClosedMessage);
            }
        }

        private static DateTime GetBookingStartTime(Bookings booking)
        {
            if (!booking.BookingDate.HasValue)
                throw new InvalidOperationException("Booking must have date.");
            var startTimes = booking.BookingSlots
                .Where(slot => slot.Slot?.StartTime.HasValue == true)
                .Select(slot => slot.Slot!.StartTime!.Value)
                .ToList();
            if (startTimes.Count == 0)
                throw new InvalidOperationException("Booking must have at least one slot with start time.");
            return booking.BookingDate.Value.ToDateTime(startTimes.Min());
        }

        private static string BuildRecoveryReason(string? reason, string? description)
        {
            var normalizedReason = reason?.Trim() ?? string.Empty;
            if (normalizedReason.Length == 0 || normalizedReason.Length > MaxReasonLength)
                throw new ArgumentException($"Closure reason must contain between 1 and {MaxReasonLength} characters", nameof(reason));
            var normalizedDescription = description?.Trim();
            if (normalizedDescription?.Length > MaxReasonLength) throw new ArgumentException($"Description cannot exceed {MaxReasonLength} characters", nameof(description));
            return string.IsNullOrEmpty(normalizedDescription) ? normalizedReason : $"{normalizedReason} - {normalizedDescription}";
        }

        private static RecoveryResultDto Success(Guid recoveryId, Guid? bookingId, Guid? optionId, RecoveryPriceDifferenceDto? difference, string message)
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

        private static RecoveryResultDto Failure(Guid recoveryId, Guid? bookingId, Guid? optionId, RecoveryPriceDifferenceDto? difference, string message)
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
                throw new ArgumentException("Id must not be empty.", parameterName);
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
                    _logger.LogError(rollbackException, "Rollback failed while handling a recovery operation failure");
                }
                _context.ChangeTracker.Clear();
                if (ContainsSqlServerDeadlock(exception))
                    throw new ConcurrencyConflictException("Recovery operation conflicted with another database transaction. Please retry the request", exception);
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