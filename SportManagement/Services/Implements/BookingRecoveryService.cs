using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Fields.Requests;
using SportManagement.DTOs.Fields.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
using static SportManagement.Services.Implements.RecoveryRules;

namespace SportManagement.Services.Implements
{
    /// Quản lý vòng đời recovery và hoàn tiền liên quan.
    public class BookingRecoveryService : IBookingRecoveryService
    {
        private const int MaxReasonLength = 500;
        private const int MaxRefundReasonLength = 450;

        private DateTime LocalNow => DateTime.UtcNow.AddHours(7);

        private readonly IBookingRecoveryRepository _recoveryRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IFieldRepository _fieldRepository;
        private readonly IUserRepository _userRepository;
        private readonly INotificationService _notificationService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IRefundService _refundService;
        private readonly IRecoveryOptionService _optionService;
        private readonly IRecoveryClosureService _closure;
        private readonly RecoverySettings _settings;
        private readonly ILogger<BookingRecoveryService> _logger;

        public BookingRecoveryService(
            IBookingRecoveryRepository recoveryRepository,
            IBookingRepository bookingRepository,
            IFieldRepository fieldRepository,
            IUserRepository userRepository,
            IUnitOfWork unitOfWork,
            INotificationService notificationService,
            IRefundService refundService,
            IRecoveryOptionService optionService,
            IRecoveryClosureService closure,
            IOptions<RecoverySettings> settings,
            ILogger<BookingRecoveryService> logger)
        {
            _recoveryRepository = recoveryRepository;
            _bookingRepository = bookingRepository;
            _fieldRepository = fieldRepository;
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _notificationService = notificationService;
            _refundService = refundService;
            _optionService = optionService;
            _closure = closure;
            _settings = settings.Value;
            _logger = logger;
        }

        // Đóng sân và tạo recovery cho booking bị ảnh hưởng.
        public async Task<CloseFieldResultDto> CloseFieldAsync(Guid ownerId, CloseFieldDto request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (ownerId == Guid.Empty)
                throw new ArgumentException("OwnerId is required.", nameof(ownerId));

            if (request.FieldId == Guid.Empty)
                throw new ArgumentException("FieldId is required.", nameof(request));

            if (string.IsNullOrWhiteSpace(request.Reason))
                throw new ArgumentException("Closure reason is required.", nameof(request));

            await RoleGuard.RequireActiveAsync(
                _userRepository, ownerId, "Owner", "Your account is not approved to manage fields.");

            var field = await _fieldRepository.GetByIdAndOwnerAsync(request.FieldId, ownerId)
                ?? throw new KeyNotFoundException("Field was not found or does not belong to this owner.");

            // Cho phép chạy lại khi sân đã Maintenance để xử lý các booking còn sót.
            if (field.Status != FieldStatus.Active && field.Status != FieldStatus.Maintenance)
                throw new InvalidOperationException("Only an Active or Maintenance field can be closed.");

            var reason = request.Reason.Trim();

            if (field.Status == FieldStatus.Active)
            {
                field.Status = FieldStatus.Maintenance;
                await _fieldRepository.UpdateAsync(field);
            }

            var result = new CloseFieldResultDto
            {
                FieldId = field.Id,
                FieldStatus = field.Status
            };

            // Lấy booking sắp tới theo ngày giờ Việt Nam.
            var upcoming = await _bookingRepository.GetUpcomingConfirmedByFieldAsync(
                field.Id, DateOnly.FromDateTime(LocalNow));
            var bookingIds = upcoming.Select(b => b.Id).ToList();

            // Tải rating một lần cho cả đợt.
            var ratings = bookingIds.Count > 0 ? await _optionService.LoadCenterRatingsAsync() : new Dictionary<Guid, double?>();

            foreach (var bookingId in bookingIds)
            {
                var counted = false;

                try
                {
                    var booking = await _bookingRepository.GetByIdAsync(bookingId);

                    if (booking == null || booking.Status != BookingStatus.Confirmed)
                        continue;

                    if (GetBookingStart(booking) <= LocalNow)
                        continue;

                    if (await _recoveryRepository.HasActiveRecoveryAsync(bookingId))
                        continue;

                    result.AffectedBookings++;
                    counted = true;

                    var created = await StartRecoveryAsync(booking, field, reason, ratings);

                    if (created.BookingCancelled)
                    {
                        result.BookingsCancelled++;
                        if (created.RefundCompleted == true)
                            result.RefundsCompleted++;
                        else
                            result.RefundsNotCompleted++;
                    }
                    else
                        result.RecoveriesCreated++;

                    if (created.NotificationFailed)
                        result.NotificationsFailed++;
                }
                catch (DuplicateRecoveryException)
                {
                    // Luồng khác đã tạo recovery.
                    if (counted)
                        result.AffectedBookings--;
                }
                catch (Exception ex)
                {
                    // Lỗi một booking không dừng cả đợt.
                    result.Failed++;
                    _logger.LogError(ex, "Failed to start recovery for booking {BookingId}", bookingId);
                }
            }

            result.Message = result.AffectedBookings == 0
                ? "The field is now in Maintenance. No upcoming confirmed bookings were affected."
                : $"The field is now in Maintenance. Affected bookings: {result.AffectedBookings}, " +
                  $"replacement offers sent: {result.RecoveriesCreated}, bookings cancelled: {result.BookingsCancelled}, " +
                  $"refunds completed: {result.RefundsCompleted}, refunds not completed: {result.RefundsNotCompleted}, " +
                  $"failed: {result.Failed}, notifications failed: {result.NotificationsFailed}.";

            return result;
        }

        public async Task<RecoveryResultDto> FindReplacementOptionsAsync(Guid ownerId, Guid bookingId, string reason)
        {
            if (ownerId == Guid.Empty)
                throw new ArgumentException("OwnerId is required.", nameof(ownerId));

            if (bookingId == Guid.Empty)
                throw new ArgumentException("BookingId is required.", nameof(bookingId));

            if (string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("Cancellation reason is required.", nameof(reason));

            await RoleGuard.RequireActiveAsync(
                _userRepository, ownerId, "Owner", "Your account is not approved to manage fields.");

            var booking = await _bookingRepository.GetByIdAsync(bookingId)
                ?? throw new KeyNotFoundException($"Booking '{bookingId}' was not found.");

            var field = await _fieldRepository.GetByIdAndOwnerAsync(booking.FieldId, ownerId)
                ?? throw new UnauthorizedAccessException("The booking does not belong to a sport center of this owner.");

            if (booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException("Only a Confirmed booking can be recovered.");

            if (await _recoveryRepository.HasActiveRecoveryAsync(bookingId))
                throw new InvalidOperationException("This booking already has an active recovery.");

            RecoveryCreation created;

            try
            {
                created = await StartRecoveryAsync(booking, field, reason.Trim(), await _optionService.LoadCenterRatingsAsync());
            }
            catch (DuplicateRecoveryException)
            {
                throw new InvalidOperationException("This booking already has an active recovery.");
            }

            var message = created.BookingCancelled
                ? created.RefundCompleted == true
                    ? "No replacement field is available. The booking was cancelled and its refund was completed."
                    : "No replacement field is available. The booking was cancelled, but its refund has not completed."
                : created.NotificationFailed
                    ? "Replacement options were created, but the notification to the player failed and must be resent."
                    : "Replacement options were created and sent to the player.";

            if (created.BookingCancelled && created.NotificationFailed)
                message += " The player notification also failed and must be resent.";

            return new RecoveryResultDto
            {
                IsSuccess = true,
                RecoveryId = created.RecoveryId,
                BookingId = booking.Id,
                RefundCompleted = created.RefundCompleted,
                NotificationFailed = created.NotificationFailed,
                Message = message
            };
        }


        // Đóng recovery quá hạn.
        public async Task<int> ExpireOverdueRecoveriesAsync()
        {
            var overdue = await _recoveryRepository.GetExpiredAsync(DateTime.UtcNow);
            var recoveryIds = overdue.Select(r => r.Id).ToList();

            // Tiếp tục đối soát recovery Failed.
            var frozen = await _recoveryRepository.GetByStatusAsync(BookingRecoveryStatus.Failed, 100);
            recoveryIds.AddRange(frozen.Select(r => r.Id));

            var processed = 0;

            foreach (var recoveryId in recoveryIds)
            {
                try
                {
                    if (await _closure.ExpireRecoveryAsync(recoveryId))
                        processed++;
                }
                catch (Exception ex)
                {
                    // Lỗi một recovery không dừng job.
                    _logger.LogError(ex, "Failed to expire recovery {RecoveryId}", recoveryId);
                }
            }

            if (processed > 0)
                _logger.LogInformation("Expire recovery job processed {Count} offer(s).", processed);

            return processed;
        }

        // Thử lại refund cho booking bị recovery hủy.
        public async Task<int> RetryPendingRefundsAsync()
        {
            var since = DateTime.UtcNow.AddHours(-Math.Max(1, _settings.RefundRetryWindowHours));

            var closed = await _recoveryRepository.GetResolvedSinceAsync(
                since,
                new[] { BookingRecoveryStatus.Expired, BookingRecoveryStatus.Cancelled, BookingRecoveryStatus.Rejected });
            var recovered = await _recoveryRepository.GetResolvedSinceAsync(
                since, new[] { BookingRecoveryStatus.Recovered });

            var retried = 0;

            // Retry refund Failed bằng idempotency key cũ.
            try
            {
                retried += await _refundService.RetryRecoveryRefundsAsync(50);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Retrying failed refund records failed.");
            }

            foreach (var recovery in recovered)
            {
                if (recovery.Booking == null)
                    continue;

                foreach (var option in recovery.RecoveryOptions.Where(option =>
                             option.Status == RecoveryOptionStatus.Selected
                             && option.PriceDifference < 0m
                             && !option.CompletedPaymentId.HasValue))
                {
                    var idempotencyKey = $"recovery-cheaper:{recovery.Id}:{option.Id}";
                    try
                    {
                        if (await _refundService.HasRecoveryRefundAsync(idempotencyKey))
                            continue;

                        var netPaid = await _refundService.GetNetPaidAsync(recovery.BookingId);
                        var amount = Math.Min(-option.PriceDifference, Math.Max(0m, netPaid));
                        if (amount <= 0m)
                            continue;

                        var outcome = await _closure.RefundAsync(
                            recovery.BookingId,
                            amount,
                            "Replacement field is cheaper - price difference refund",
                            idempotencyKey);
                        if (outcome)
                            retried++;
                        else
                            _logger.LogWarning(
                                "Recovery price-difference refund for recovery {RecoveryId} is still pending.",
                                recovery.Id);
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception,
                            "Recovery price-difference refund retry failed for recovery {RecoveryId}.",
                            recovery.Id);
                    }
                }
            }

            // Bù refund còn thiếu nếu tiến trình dừng trước khi tạo refund.
            foreach (var recovery in closed)
            {
                var booking = recovery.Booking;

                if (booking == null || booking.Status != BookingStatus.Cancelled)
                {
                    continue;
                }

                var wasCancelledByRecovery =
                    recovery.Status == BookingRecoveryStatus.Cancelled ||
                    (recovery.Status == BookingRecoveryStatus.Expired
                        && string.Equals(
                            booking.CancellationReason,
                            RecoveryExpiredCancellationReason,
                            StringComparison.Ordinal)) ||
                    (recovery.Status == BookingRecoveryStatus.Rejected
                        && booking.CancellationReason?.StartsWith(
                            RecoveryRejectedCancellationPrefix,
                            StringComparison.Ordinal) == true);
                if (!wasCancelledByRecovery)
                {
                    continue;
                }

                try
                {
                    var net = await _refundService.GetNetPaidAsync(booking.Id);

                    if (net <= 0m)
                        continue;

                    _logger.LogWarning("Retrying refund of {Amount} for booking {BookingId} cancelled by recovery {RecoveryId}.",
                        net, booking.Id, recovery.Id);

                    var outcome = await _closure.RefundAsync(booking.Id, net,
                        booking.CancellationReason ?? "Recovery cancelled the booking", $"recovery-cancel:{booking.Id}");

                    // Chỉ tính khi refund hoàn tất.
                    if (outcome)
                        retried++;
                    else
                        _logger.LogWarning("Refund retry for booking {BookingId} did not fully succeed; will try again.", booking.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Refund retry failed for booking {BookingId}.", booking.Id);
                }
            }

            return retried;
        }

        // Tạo recovery và options.

        private sealed record RecoveryCreation(
            Guid RecoveryId, bool BookingCancelled, bool? RefundCompleted, bool NotificationFailed);

        private sealed class DuplicateRecoveryException : InvalidOperationException
        {
            public DuplicateRecoveryException()
                : base("This booking already has an active recovery.") { }

            public DuplicateRecoveryException(Exception inner)
                : base("This booking already has an active recovery.", inner) { }
        }

        private async Task<RecoveryCreation> StartRecoveryAsync(
            Bookings booking, Fields originalField, string reason, Dictionary<Guid, double?> ratings)
        {
            var bookingDate = GetBookingDate(booking);
            var startLocal = GetBookingStart(booking);
            var nowUtc = DateTime.UtcNow;

            if (startLocal <= LocalNow)
                throw new InvalidOperationException("The booking has already started, so it cannot be recovered.");

            var slotIds = booking.BookingSlots.Select(s => s.SlotId).Distinct().ToList();

            if (slotIds.Count == 0)
                throw new InvalidOperationException("The booking has no slots.");

            var recovery = new BookingRecoveries
            {
                BookingId = booking.Id,
                Reason = Truncate(reason, MaxReasonLength)
            };

            var offerExpiresAt = ComputeExpiresAtUtc(startLocal, nowUtc);
            var offerWindowExpired = offerExpiresAt <= nowUtc;

            // Không tạo offer nếu đã hết thời gian chấp nhận.
            IReadOnlyList<RecoveryOptions> options = offerWindowExpired
                ? Array.Empty<RecoveryOptions>()
                : await _optionService.CreateOptionsAsync(
                    recovery.Id, booking, originalField, slotIds, bookingDate, ratings);

            if (options.Count > 0)
            {
                recovery.Status = BookingRecoveryStatus.OptionsAvailable;
                recovery.ExpiresAt = offerExpiresAt;

                foreach (var option in options)
                    recovery.RecoveryOptions.Add(option);

                try
                {
                    // Kiểm tra và tạo trong cùng transaction để tránh recovery trùng.
                    await _unitOfWork.ExecuteInTransactionAsync(async () =>
                    {
                        if (await _recoveryRepository.HasActiveRecoveryAsync(booking.Id))
                            throw new DuplicateRecoveryException();

                        if (!await _bookingRepository.TryMarkRecoveryRequiredAsync(booking.Id))
                            throw new InvalidOperationException("The booking changed state and can no longer be recovered.");

                        await _recoveryRepository.AddAsync(recovery);
                    }, IsolationLevel.Serializable);
                }
                catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
                {
                    throw new DuplicateRecoveryException(ex);
                }

                var notified = await _closure.TrySendNotificationAsync(
                    () => _notificationService.NotifyRecoveryOptionsAvailableAsync(recovery.Id),
                    "recovery options available", recovery.Id);

                return new RecoveryCreation(recovery.Id, false, null, !notified);
            }

            var cancelReason = offerWindowExpired
                ? $"{RecoveryCancellationPrefix}Recovery offer window already expired"
                : Truncate(
                    $"{RecoveryCancellationPrefix}{reason.TrimEnd('.')} - no replacement field available",
                    MaxRefundReasonLength);

            recovery.Status = BookingRecoveryStatus.Cancelled;
            recovery.ResolvedAt = nowUtc;

            var cancelledNow = false;

            try
            {
                cancelledNow = await _unitOfWork.ExecuteInTransactionAsync(async () =>
                {
                    if (await _recoveryRepository.HasActiveRecoveryAsync(booking.Id))
                        throw new DuplicateRecoveryException();

                    if (!await _bookingRepository.TryCancelAsync(booking.Id, RecoverableStatuses, cancelReason, nowUtc))
                        return false;

                    await _recoveryRepository.AddAsync(recovery);
                    return true;
                }, IsolationLevel.Serializable);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                throw new DuplicateRecoveryException(ex);
            }

            if (!cancelledNow)
                throw new InvalidOperationException("The booking changed state and can no longer be recovered.");

            var cancelNotified = await _closure.TrySendNotificationAsync(
                () => _notificationService.NotifyBookingCancelledAsync(booking.Id),
                "booking cancelled", booking.Id);

            var refundCompleted = await _closure.RefundNetPaidAsync(booking.Id, cancelReason);

            return new RecoveryCreation(recovery.Id, true, refundCompleted, !cancelNotified);
        }


        private DateTime ComputeExpiresAtUtc(DateTime startLocal, DateTime nowUtc)
        {
            var startUtc = LocalToUtc(startLocal);
            var expiresAt = startUtc.AddMinutes(-Math.Max(0, _settings.ExpireBeforeStartMinutes));

            return expiresAt <= nowUtc ? nowUtc : expiresAt;
        }

        private DateTime LocalToUtc(DateTime local)
        {
            return DateTime.SpecifyKind(local.AddHours(-7), DateTimeKind.Utc);
        }

        private static string Truncate(string value, int max) =>
            value.Length <= max ? value : value[..max];
    }
}
