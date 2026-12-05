using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportManagement.Data;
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
    ///Quản lý options recovery và quy trình chấp nhận.
    public class RecoveryOptionService : IRecoveryOptionService
    {
        private const int CandidatePageSize = 100;
        private const int MaxSwapAttempts = 3;

        private readonly AppDbContext _context;
        private readonly IBookingRecoveryRepository _recoveryRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IFieldRepository _fieldRepository;
        private readonly IAvailabilityService _availabilityService;
        private readonly IPricingService _pricingService;
        private readonly ISportCenterRepository _sportCenterRepository;
        private readonly INotificationService _notificationService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPaymentService _paymentService;
        private readonly IRecoveryClosureService _closure;
        private readonly RecoverySettings _settings;
        private readonly ILogger<RecoveryOptionService> _logger;

        public RecoveryOptionService(
            AppDbContext context,
            IBookingRecoveryRepository recoveryRepository,
            IBookingRepository bookingRepository,
            IFieldRepository fieldRepository,
            IAvailabilityService availabilityService,
            IPricingService pricingService,
            ISportCenterRepository sportCenterRepository,
            IUnitOfWork unitOfWork,
            INotificationService notificationService,
            IPaymentService paymentService,
            IRecoveryClosureService closure,
            IOptions<RecoverySettings> settings,
            ILogger<RecoveryOptionService> logger)
        {
            _context = context;
            _recoveryRepository = recoveryRepository;
            _bookingRepository = bookingRepository;
            _fieldRepository = fieldRepository;
            _availabilityService = availabilityService;
            _pricingService = pricingService;
            _sportCenterRepository = sportCenterRepository;
            _unitOfWork = unitOfWork;
            _notificationService = notificationService;
            _paymentService = paymentService;
            _closure = closure;
            _settings = settings.Value;
            _logger = logger;
        }

        // Truy vấn options.
        public async Task<RecoveryOptionResponseDto> GetOffersAsync(Guid userId, Guid recoveryId)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("UserId is required.", nameof(userId));

            if (recoveryId == Guid.Empty)
                throw new ArgumentException("RecoveryId is required.", nameof(recoveryId));

            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId)
                ?? throw new KeyNotFoundException($"Recovery '{recoveryId}' was not found.");

            EnsureRecoveryOwner(recovery, userId);

            return await MapOffersAsync(recovery);
        }

        public async Task<RecoveryOptionResponseDto?> GetOffersByBookingAsync(Guid userId, Guid bookingId)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("UserId is required.", nameof(userId));

            if (bookingId == Guid.Empty)
                throw new ArgumentException("BookingId is required.", nameof(bookingId));

            var recovery = await _recoveryRepository.GetByBookingIdAsync(bookingId);

            if (recovery == null)
                return null;

            EnsureRecoveryOwner(recovery, userId);

            return await MapOffersAsync(recovery);
        }

        // Chỉ một request có thể claim option và bắt đầu thanh toán.
        public async Task<RecoveryResultDto> RejectRecoveryAsync(Guid userId, RejectRecoveryDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (userId == Guid.Empty)
                throw new ArgumentException("UserId is required.", nameof(userId));
            if (request.RecoveryId == Guid.Empty)
                throw new ArgumentException("RecoveryId is required.", nameof(request));
            if (request.Reason?.Length > 400)
                throw new ArgumentException("The rejection reason cannot exceed 400 characters.", nameof(request));

            var recovery = await _recoveryRepository.GetByIdAsync(request.RecoveryId)
                ?? throw new KeyNotFoundException($"Recovery '{request.RecoveryId}' was not found.");
            EnsureRecoveryOwner(recovery, userId);

            if (recovery.Status == BookingRecoveryStatus.OptionsAvailable
                && recovery.ExpiresAt.HasValue
                && recovery.ExpiresAt.Value <= DateTime.UtcNow)
            {
                await _closure.ExpireRecoveryAsync(recovery.Id);
                return Fail(recovery.Id, recovery.BookingId, "This recovery offer has expired.");
            }

            if (recovery.Status != BookingRecoveryStatus.OptionsAvailable)
                return Fail(recovery.Id, recovery.BookingId, "Only an available recovery offer can be rejected.");

            var reason = string.IsNullOrWhiteSpace(request.Reason)
                ? RecoveryRejectedCancellationPrefix
                : $"{RecoveryRejectedCancellationPrefix}: {request.Reason.Trim()}";
            if (reason.Length > 500)
                reason = reason.Substring(0, 500);
            var rejectedAt = DateTime.UtcNow;

            var cancelled = await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                if (!await _recoveryRepository.TryTransitionAsync(
                        recovery.Id,
                        new[] { BookingRecoveryStatus.OptionsAvailable },
                        BookingRecoveryStatus.Rejected,
                        rejectedAt,
                        notExpiredAt: rejectedAt))
                {
                    return false;
                }

                if (!await _bookingRepository.TryCancelAsync(
                        recovery.BookingId, RecoverableStatuses, reason, rejectedAt))
                {
                    throw new InvalidOperationException(
                        "The booking changed and can no longer be cancelled for recovery rejection.");
                }

                await _recoveryRepository.SetOptionsStatusAsync(
                    recovery.Id, RecoveryOptionStatus.Available, RecoveryOptionStatus.Rejected);
                await _recoveryRepository.SetOptionsStatusAsync(
                    recovery.Id, RecoveryOptionStatus.Selected, RecoveryOptionStatus.Rejected);
                return true;
            }, IsolationLevel.Serializable);

            if (!cancelled)
                return Fail(recovery.Id, recovery.BookingId, "This recovery offer is no longer available.");

            var notificationSent = await _closure.TrySendNotificationAsync(
                () => _notificationService.NotifyRecoveryRejectedAsync(recovery.Id),
                "recovery rejected", recovery.Id);

            var refundCompleted = await _closure.RefundNetPaidAsync(recovery.BookingId, reason);
            return new RecoveryResultDto
            {
                IsSuccess = true,
                RecoveryId = recovery.Id,
                BookingId = recovery.BookingId,
                RefundCompleted = refundCompleted,
                NotificationFailed = !notificationSent,
                Message = refundCompleted
                    ? "The booking was cancelled and its remaining paid amount was refunded or was zero."
                    : "The booking was cancelled, but its refund has not completed yet."
            };
        }

        public async Task<bool> ResendRecoveryOptionsNotificationAsync(Guid userId, Guid recoveryId)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("UserId is required.", nameof(userId));
            if (recoveryId == Guid.Empty)
                throw new ArgumentException("RecoveryId is required.", nameof(recoveryId));

            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId)
                ?? throw new KeyNotFoundException($"Recovery '{recoveryId}' was not found.");
            EnsureRecoveryOwner(recovery, userId);
            if (recovery.Status != BookingRecoveryStatus.OptionsAvailable)
                throw new InvalidOperationException(
                    "Notifications can only be resent for an available recovery offer.");

            return await _closure.TrySendNotificationAsync(
                () => _notificationService.ResendRecoveryOptionsAvailableAsync(recoveryId),
                "recovery options available", recoveryId);
        }

        public async Task<RecoveryResultDto> AcceptOptionAsync(Guid userId, AcceptRecoveryDto request, string clientIp)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (userId == Guid.Empty)
                throw new ArgumentException("UserId is required.", nameof(userId));

            if (request.RecoveryId == Guid.Empty)
                throw new ArgumentException("RecoveryId is required.", nameof(request));

            if (request.SelectedOptionId == Guid.Empty)
                throw new ArgumentException("SelectedOptionId is required.", nameof(request));
            if (string.IsNullOrWhiteSpace(clientIp))
                throw new ArgumentException("A client IP address is required.", nameof(clientIp));

            var recovery = await _recoveryRepository.GetByIdAsync(request.RecoveryId)
                ?? throw new KeyNotFoundException($"Recovery '{request.RecoveryId}' was not found.");

            EnsureRecoveryOwner(recovery, userId);

            var booking = await _bookingRepository.GetByIdAsync(recovery.BookingId)
                ?? throw new KeyNotFoundException($"Booking '{recovery.BookingId}' was not found.");

            var recoveryId = recovery.Id;
            var bookingId = booking.Id;
            var originalFieldId = booking.FieldId;
            var bookingDate = GetBookingDate(booking);

            // Dùng chung xử lý hết hạn với background job.
            if (recovery.Status != BookingRecoveryStatus.AwaitingUserConfirmation
                && recovery.ExpiresAt.HasValue
                && recovery.ExpiresAt.Value <= DateTime.UtcNow)
            {
                try
                {
                    await _closure.ExpireRecoveryAsync(recoveryId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to expire recovery {RecoveryId} while accepting.", recoveryId);
                }

                return Fail(recoveryId, bookingId, "This recovery offer has expired.");
            }

            if (!RecoverableStatuses.Contains(booking.Status))
                return Fail(recoveryId, bookingId, "The booking can no longer be recovered.");

            var option = recovery.RecoveryOptions.FirstOrDefault(o => o.Id == request.SelectedOptionId)
                ?? throw new KeyNotFoundException($"Recovery option '{request.SelectedOptionId}' was not found.");

            var optionId = option.Id;
            var optionFieldId = option.FieldId;

            if (recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation
                && option.Status != RecoveryOptionStatus.Selected)
            {
                return Fail(recoveryId, bookingId, "A different recovery option is already being processed.");
            }

            if (recovery.Status != BookingRecoveryStatus.AwaitingUserConfirmation
                && option.Status != RecoveryOptionStatus.Available)
            {
                return Fail(recoveryId, bookingId, "This option is no longer available.");
            }

            // Đảm bảo option vẫn khớp ngày và slots của booking.
            var slotIds = booking.BookingSlots.Select(s => s.SlotId).Distinct().ToList();
            var optionSlotIds = option.RecoveryOptionSlots.Select(s => s.SlotId).Distinct().ToList();

            if (slotIds.Count == 0 ||
                option.BookingDate != bookingDate ||
                optionFieldId == originalFieldId ||
                !slotIds.ToHashSet().SetEquals(optionSlotIds))
            {
                return Fail(recoveryId, bookingId, "This option does not match the booking anymore.");
            }

            // Dùng giá đã chốt khi tạo option.
            var difference = Round(option.PriceDifference);
            var priceDifference = BuildPriceDifference(option.Price - difference, difference);

            if (recovery.Status != BookingRecoveryStatus.AwaitingUserConfirmation
                && !await AreRecoverySlotsAvailableAsync(optionFieldId, slotIds, bookingDate))
            {
                await MarkOptionUnavailableAsync(optionId);
                return Fail(recoveryId, bookingId, "Option no longer available.", priceDifference);
            }

            // Yêu cầu đồng ý nếu phải trả thêm.
            if (difference > 0 && !request.AgreeToPayDifference)
                return Fail(recoveryId, bookingId,
                    "The selected field costs more. Please agree to pay the price difference to continue.",
                    priceDifference);

            if (recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation)
            {
                if (difference <= 0m)
                    return Fail(recoveryId, bookingId, "Another recovery option is already being processed.");

                if (option.PendingPaymentId.HasValue)
                {
                    var currentPayment = await _context.Payments
                        .AsNoTracking()
                        .Where(item => item.Id == option.PendingPaymentId.Value)
                        .Select(item => new { item.Status, item.ExpiresAt })
                        .FirstOrDefaultAsync();
                    if (currentPayment?.Status is PaymentStatus.Succeeded or PaymentStatus.Processing)
                    {
                        return Fail(
                            recoveryId,
                            bookingId,
                            "The recovery payment is already being processed. Wait for its result before retrying.");
                    }

                    if (currentPayment != null
                        && (currentPayment.Status != PaymentStatus.Pending
                            || currentPayment.ExpiresAt <= DateTime.UtcNow))
                    {
                        return Fail(
                            recoveryId,
                            bookingId,
                            "The current recovery payment is being reconciled. Refresh the recovery status before retrying.");
                    }
                }

                var existingPayment = await _paymentService.CreateRecoveryPaymentAsync(
                    recoveryId, optionId, userId, clientIp);
                if (existingPayment.Payment.Status != PaymentStatus.Pending
                    || !existingPayment.Payment.ExpiresAt.HasValue
                    || existingPayment.Payment.ExpiresAt.Value <= DateTime.UtcNow)
                {
                    return Fail(
                        recoveryId,
                        bookingId,
                        "A valid pending recovery payment is not available. Refresh the recovery status.");
                }
                return BuildPendingPaymentResult(recoveryId, bookingId, optionId, priceDifference, existingPayment);
            }

            if (recovery.Status != BookingRecoveryStatus.OptionsAvailable)
                return Fail(recoveryId, bookingId, "This recovery offer is no longer available.");

            // Claim nguyên tử để tránh thu tiền hai lần.
            var claimed = await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                if (!await _recoveryRepository.TryTransitionAsync(
                        recoveryId,
                        new[] { BookingRecoveryStatus.OptionsAvailable },
                        BookingRecoveryStatus.AwaitingUserConfirmation,
                        resolvedAt: null,
                        notExpiredAt: DateTime.UtcNow))
                {
                    return false;
                }

                if (!await _recoveryRepository.TrySelectOptionAsync(recoveryId, optionId))
                    throw new InvalidOperationException("The selected recovery option changed while being claimed.");

                return true;
            }, IsolationLevel.Serializable);

            if (!claimed)
                return Fail(recoveryId, bookingId,
                    "This recovery offer is being processed or is no longer available.");

            try
            {
                if (difference > 0m)
                {
                    var payment = await _paymentService.CreateRecoveryPaymentAsync(
                        recoveryId, optionId, userId, clientIp);
                    if (payment.Payment.Status != PaymentStatus.Pending
                        || !payment.Payment.ExpiresAt.HasValue
                        || payment.Payment.ExpiresAt.Value <= DateTime.UtcNow)
                    {
                        return Fail(
                            recoveryId,
                            bookingId,
                            "A valid pending recovery payment is not available. Refresh the recovery status.");
                    }
                    return BuildPendingPaymentResult(recoveryId, bookingId, optionId, priceDifference, payment);
                }

                var result = await ProcessClaimedAcceptAsync(
                    recoveryId, bookingId, originalFieldId, optionId, optionFieldId,
                    slotIds, bookingDate, difference, priceDifference);
                return result;
            }
            finally
            {
                if (difference <= 0m)
                    await _closure.ReleaseClaimAsync(recoveryId, optionId);
            }
        }

        public async Task<bool> HandlePaymentResultAsync(Guid paymentId)
        {
            if (paymentId == Guid.Empty)
                throw new ArgumentException("PaymentId is required.", nameof(paymentId));

            var payment = await _context.Payments
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == paymentId);
            if (payment == null)
                throw new KeyNotFoundException($"Payment '{paymentId}' was not found.");
            if (!payment.RecoveryOptionId.HasValue)
                return true;
            if (payment.RecoveryHandled)
                return true;
            if (payment.Status is PaymentStatus.Pending or PaymentStatus.Processing)
                return false;

            var option = await _context.RecoveryOptions
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == payment.RecoveryOptionId.Value)
                ?? throw new InvalidOperationException("The recovery payment has no matching option.");
            var recovery = await _recoveryRepository.GetByIdAsync(option.RecoveryId)
                ?? throw new InvalidOperationException("The recovery payment's recovery was not found.");

            if (payment.Status is PaymentStatus.Failed or PaymentStatus.Expired or PaymentStatus.Cancelled)
            {
                if (option.PendingPaymentId != paymentId)
                {
                    await MarkRecoveryPaymentHandledAsync(paymentId);
                    await CloseRecoveryIfBookingIsNotRecoverableAsync(recovery.BookingId);
                    return true;
                }

                var released = await _unitOfWork.ExecuteInTransactionAsync(async () =>
                {
                    var ownsCurrentClaim = await _context.RecoveryOptions
                        .AnyAsync(item => item.Id == option.Id && item.PendingPaymentId == paymentId);
                    if (!ownsCurrentClaim)
                        return false;

                    var currentStatus = await _context.BookingRecoveries
                        .AsNoTracking()
                        .Where(item => item.Id == recovery.Id)
                        .Select(item => (BookingRecoveryStatus?)item.Status)
                        .FirstOrDefaultAsync();
                    var bookingStatus = await _context.Bookings
                        .AsNoTracking()
                        .Where(item => item.Id == recovery.BookingId)
                        .Select(item => (BookingStatus?)item.Status)
                        .FirstOrDefaultAsync();
                    var bookingCanRecover = bookingStatus.HasValue
                        && RecoverableStatuses.Contains(bookingStatus.Value);

                    if (currentStatus == BookingRecoveryStatus.AwaitingUserConfirmation && bookingCanRecover)
                    {
                        var transitioned = await _recoveryRepository.TryTransitionAsync(
                            recovery.Id,
                            new[] { BookingRecoveryStatus.AwaitingUserConfirmation },
                            BookingRecoveryStatus.OptionsAvailable,
                            resolvedAt: null);
                        if (!transitioned)
                            return false;
                    }

                    await _context.RecoveryOptions
                        .Where(item => item.Id == option.Id && item.PendingPaymentId == paymentId)
                        .ExecuteUpdateAsync(update => update
                            .SetProperty(
                                item => item.Status,
                                bookingCanRecover ? RecoveryOptionStatus.Available : RecoveryOptionStatus.Expired)
                            .SetProperty(item => item.PendingPaymentId, (Guid?)null));
                    await _context.Payments
                        .Where(item => item.Id == paymentId)
                        .ExecuteUpdateAsync(update => update.SetProperty(item => item.RecoveryHandled, true));
                    return true;
                });
                if (!released)
                    return false;

                await CloseRecoveryIfBookingIsNotRecoverableAsync(recovery.BookingId);

                var latest = await _context.BookingRecoveries
                    .AsNoTracking()
                    .Where(item => item.Id == recovery.Id)
                    .Select(item => new { item.Status, item.ExpiresAt })
                    .FirstOrDefaultAsync();
                if (latest?.Status == BookingRecoveryStatus.OptionsAvailable
                    && latest.ExpiresAt.HasValue
                    && latest.ExpiresAt.Value <= DateTime.UtcNow)
                {
                    await _closure.ExpireRecoveryAsync(recovery.Id);
                }

                return true;
            }
            if (payment.Status != PaymentStatus.Succeeded)
                return false;

            var booking = await _bookingRepository.GetByIdAsync(recovery.BookingId)
                ?? throw new InvalidOperationException("The recovery payment's booking was not found.");
            var recoveryExpired = !recovery.ExpiresAt.HasValue
                || DateTime.UtcNow >= recovery.ExpiresAt.Value;
            var paymentWindowInvalid = !payment.ExpiresAt.HasValue
                || !payment.PaidAt.HasValue
                || !recovery.ExpiresAt.HasValue
                || DateTime.UtcNow > payment.ExpiresAt.Value
                || payment.ExpiresAt.Value > recovery.ExpiresAt.Value
                || payment.PaidAt.Value > payment.ExpiresAt.Value
                || payment.PaidAt.Value > recovery.ExpiresAt.Value
                || recoveryExpired;

            if (recovery.Status == BookingRecoveryStatus.Recovered
                && option.Status == RecoveryOptionStatus.Selected
                && booking.FieldId == option.FieldId
                && option.CompletedPaymentId == paymentId)
            {
                return true;
            }

            if (option.PendingPaymentId != paymentId
                || recovery.Status != BookingRecoveryStatus.AwaitingUserConfirmation
                || paymentWindowInvalid)
            {
                var orphanRefunded = await _closure.RefundPaymentAsync(
                    paymentId,
                    payment.Amount,
                    "Recovery payment arrived after the recovery claim was no longer active",
                    $"recovery-orphan-payment:{paymentId}");
                if (!orphanRefunded)
                    return false;

                await _context.RecoveryOptions
                    .Where(item => item.Id == option.Id && item.PendingPaymentId == paymentId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.PendingPaymentId, (Guid?)null));
                await MarkRecoveryPaymentHandledAsync(paymentId);
                await CloseRecoveryIfBookingIsNotRecoverableAsync(recovery.BookingId);
                if (paymentWindowInvalid
                    && recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation
                    && option.PendingPaymentId == paymentId)
                {
                    await _closure.ReleaseClaimAsync(recovery.Id, option.Id);
                }
                return true;
            }

            var slotIds = booking.BookingSlots.Select(item => item.SlotId).Distinct().ToList();
            var bookingDate = GetBookingDate(booking);
            var difference = option.PriceDifference;
            var swapped = false;

            if (recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation
                && option.Status == RecoveryOptionStatus.Selected
                && RecoverableStatuses.Contains(booking.Status)
                && booking.FieldId == option.OriginalFieldId
                && slotIds.Count > 0
                && option.BookingDate == bookingDate
                && await AreRecoverySlotsAvailableAsync(option.FieldId, slotIds, bookingDate))
            {
                swapped = await _unitOfWork.ExecuteInTransactionAsync(async () =>
                {
                    if (!await _context.RecoveryOptions.AnyAsync(item =>
                            item.Id == option.Id
                            && item.PendingPaymentId == paymentId
                            && item.Status == RecoveryOptionStatus.Selected))
                    {
                        return false;
                    }
                    if (!await AreRecoverySlotsAvailableAsync(option.FieldId, slotIds, bookingDate))
                        return false;
                    if (!await _bookingRepository.TryMoveToFieldAsync(
                            booking.Id, option.OriginalFieldId, option.FieldId, difference, RecoverableStatuses))
                    {
                        throw new InvalidOperationException("The booking changed before the recovery payment could be applied.");
                    }

                    await _recoveryRepository.RejectOtherOptionsAsync(recovery.Id, option.Id);
                    if (!await _recoveryRepository.TryTransitionAsync(
                            recovery.Id,
                            new[] { BookingRecoveryStatus.AwaitingUserConfirmation },
                            BookingRecoveryStatus.Recovered,
                            DateTime.UtcNow))
                    {
                        throw new InvalidOperationException("The recovery claim was lost before the payment could be applied.");
                    }

                    var updatedOption = await _context.RecoveryOptions
                        .Where(item => item.Id == option.Id && item.PendingPaymentId == paymentId)
                        .ExecuteUpdateAsync(update => update
                            .SetProperty(item => item.PendingPaymentId, (Guid?)null)
                            .SetProperty(item => item.CompletedPaymentId, (Guid?)paymentId));
                    if (updatedOption != 1)
                        throw new InvalidOperationException("The selected recovery payment changed while being applied.");
                    await _context.Payments
                        .Where(item => item.Id == paymentId)
                        .ExecuteUpdateAsync(update => update.SetProperty(item => item.RecoveryHandled, true));
                    return true;
                }, IsolationLevel.Serializable);
            }

            if (swapped)
            {
                await _closure.TrySendNotificationAsync(
                    () => _notificationService.NotifyRecoveryAcceptedAsync(recovery.Id),
                    "recovery accepted", recovery.Id);
                return true;
            }

            if (await _context.Payments
                    .AsNoTracking()
                    .AnyAsync(item => item.Id == paymentId && item.RecoveryHandled))
            {
                return true;
            }

            var refunded = await _closure.RefundPaymentAsync(
                paymentId,
                payment.Amount,
                "Booking could not be moved after the recovery payment",
                $"recovery-swap-failed:{recovery.Id}:{option.Id}:{paymentId}");
            if (!refunded)
            {
                _logger.LogCritical(
                    "Recovery payment {PaymentId} succeeded but recovery {RecoveryId} could not be completed or refunded.",
                    paymentId, recovery.Id);
                return false;
            }

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                var stillOwnsClaim = await _context.RecoveryOptions
                    .AnyAsync(item => item.Id == option.Id && item.PendingPaymentId == paymentId);
                if (stillOwnsClaim)
                {
                    await _recoveryRepository.MarkOptionUnavailableAsync(option.Id);
                    var currentBooking = await _bookingRepository.GetByIdAsync(booking.Id);
                    var targetStatus = currentBooking != null && RecoverableStatuses.Contains(currentBooking.Status)
                        ? BookingRecoveryStatus.OptionsAvailable
                        : BookingRecoveryStatus.Rejected;
                    var transitioned = await _recoveryRepository.TryTransitionAsync(
                        recovery.Id,
                        new[] { BookingRecoveryStatus.AwaitingUserConfirmation },
                        targetStatus,
                        targetStatus == BookingRecoveryStatus.Rejected ? DateTime.UtcNow : null);
                    if (transitioned && targetStatus == BookingRecoveryStatus.Rejected)
                    {
                        await _recoveryRepository.SetOptionsStatusAsync(
                            recovery.Id, RecoveryOptionStatus.Available, RecoveryOptionStatus.Expired);
                    }
                    await _context.RecoveryOptions
                        .Where(item => item.Id == option.Id && item.PendingPaymentId == paymentId)
                        .ExecuteUpdateAsync(update => update.SetProperty(item => item.PendingPaymentId, (Guid?)null));
                }
                await _context.Payments
                    .Where(item => item.Id == paymentId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.RecoveryHandled, true));
                return true;
            });
            return true;
        }

        public async Task<int> ReconcileRecoveryPaymentsAsync()
        {
            var paymentIds = await _context.Payments
                .AsNoTracking()
                .Where(item => item.RecoveryOptionId != null
                    && !item.RecoveryHandled
                    && item.Status != PaymentStatus.Pending
                    && item.Status != PaymentStatus.Processing)
                .OrderBy(item => item.CreatedAt)
                .Select(item => item.Id)
                .Take(200)
                .ToListAsync();

            var processed = 0;
            foreach (var paymentId in paymentIds)
            {
                try
                {
                    if (await HandlePaymentResultAsync(paymentId))
                        processed++;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Failed to reconcile recovery payment {PaymentId}.", paymentId);
                }
            }

            return processed;
        }

        private Task<int> MarkRecoveryPaymentHandledAsync(Guid paymentId)
        {
            return _context.Payments
                .Where(item => item.Id == paymentId)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.RecoveryHandled, true));
        }

        private async Task CloseRecoveryIfBookingIsNotRecoverableAsync(Guid bookingId)
        {
            var bookingStatus = await _context.Bookings
                .AsNoTracking()
                .Where(item => item.Id == bookingId)
                .Select(item => (BookingStatus?)item.Status)
                .FirstOrDefaultAsync();

            if (!bookingStatus.HasValue || !RecoverableStatuses.Contains(bookingStatus.Value))
                await _closure.CloseForBookingAsync(bookingId);
        }

        private static RecoveryResultDto BuildPendingPaymentResult(
            Guid recoveryId,
            Guid bookingId,
            Guid optionId,
            RecoveryPriceDifferenceDto difference,
            SportManagement.DTOs.Payments.Responses.CreatePaymentResponseDto payment)
        {
            return new RecoveryResultDto
            {
                IsSuccess = true,
                RecoveryId = recoveryId,
                BookingId = bookingId,
                SelectedOptionId = optionId,
                PaymentId = payment.Payment.Id,
                PaymentUrl = payment.PaymentUrl,
                PriceDifference = difference,
                Message = "Complete the additional payment to confirm the replacement field."
            };
        }

        private enum SwapResult { Swapped, SlotTaken, OptionUnavailable, BookingChanged, Error }

        // Buộc rollback khi không thể hoàn tất swap.
        private sealed class SwapAbortedException : Exception
        {
            public SwapResult Result { get; }
            public SwapAbortedException(SwapResult result) : base(result.ToString()) { Result = result; }
        }

        private async Task<RecoveryResultDto> ProcessClaimedAcceptAsync(
            Guid recoveryId, Guid bookingId, Guid originalFieldId, Guid optionId, Guid optionFieldId,
            List<Guid> slotIds, DateOnly bookingDate, decimal difference, RecoveryPriceDifferenceDto priceDifference)
        {
            if (difference > 0m)
                throw new InvalidOperationException("Positive recovery price differences must be paid through the VNPay callback flow.");

            // Kiểm tra availability trước khi swap.
            if (!await AreRecoverySlotsAvailableAsync(optionFieldId, slotIds, bookingDate))
            {
                await MarkOptionUnavailableAsync(optionId);
                return Fail(recoveryId, bookingId, "Option no longer available.");
            }

            // Kiểm tra lại option trước khi swap.
            if (!await _context.RecoveryOptions.AsNoTracking().AnyAsync(item =>
                    item.Id == optionId
                    && item.RecoveryId == recoveryId
                    && item.Status == RecoveryOptionStatus.Selected))
                return Fail(recoveryId, bookingId, "This option is no longer available.");

            // Swap trong transaction Serializable để tránh chiếm slot trùng.
            Func<Task<SwapResult>> swapOnce = () => _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                // Đọc lại availability trong transaction.
                if (!await AreRecoverySlotsAvailableAsync(optionFieldId, slotIds, bookingDate))
                    return SwapResult.SlotTaken;

                if (!await _context.RecoveryOptions.AsNoTracking().AnyAsync(item =>
                        item.Id == optionId
                        && item.RecoveryId == recoveryId
                        && item.Status == RecoveryOptionStatus.Selected))
                    return SwapResult.OptionUnavailable;

                // Chỉ đổi sân khi booking vẫn hợp lệ và còn ở sân cũ.
                if (!await _bookingRepository.TryMoveToFieldAsync(
                        bookingId, originalFieldId, optionFieldId, difference, RecoverableStatuses))
                {
                    throw new SwapAbortedException(SwapResult.BookingChanged);
                }

                await _recoveryRepository.RejectOtherOptionsAsync(recoveryId, optionId);

                var recovered = await _recoveryRepository.TryTransitionAsync(
                    recoveryId,
                    new[] { BookingRecoveryStatus.AwaitingUserConfirmation },
                    BookingRecoveryStatus.Recovered,
                    DateTime.UtcNow);

                // Rollback nếu claim không còn hiệu lực.
                if (!recovered)
                    throw new InvalidOperationException("The recovery claim was lost before the swap completed.");

                return SwapResult.Swapped;
            }, IsolationLevel.Serializable);

            // Thử lại deadlock trước khi hoàn tiền.
            SwapResult swap;
            var attempt = 0;

            while (true)
            {
                attempt++;

                try
                {
                    swap = await swapOnce();
                    break;
                }
                catch (SwapAbortedException aborted)
                {
                    swap = aborted.Result;
                    break;
                }
                catch (Exception ex) when (ServiceExecutionHelpers.IsSqlServerDeadlock(ex)
                    && attempt < MaxSwapAttempts)
                {
                    _logger.LogWarning(ex, "Swap for recovery {RecoveryId} was a deadlock victim (attempt {Attempt}); retrying.",
                        recoveryId, attempt);
                    await Task.Delay(TimeSpan.FromMilliseconds(100 * attempt));
                }
                catch (Exception ex)
                {
                    swap = SwapResult.Error;
                    _logger.LogError(ex, "Booking swap failed for recovery {RecoveryId}", recoveryId);
                    break;
                }
            }

            if (swap != SwapResult.Swapped)
            {
                switch (swap)
                {
                    case SwapResult.SlotTaken:
                        // Slot vừa bị chiếm.
                        await MarkOptionUnavailableAsync(optionId);
                        return Fail(recoveryId, bookingId, "Option no longer available.", priceDifference);

                    case SwapResult.OptionUnavailable:
                        return Fail(recoveryId, bookingId, "This option is no longer available.", priceDifference);

                    case SwapResult.BookingChanged:
                        return Fail(recoveryId, bookingId, "The booking can no longer be recovered.", priceDifference);

                    default:
                        return Fail(recoveryId, bookingId,
                            "The booking could not be moved to the selected field.", priceDifference);
                }
            }

            var message = "Your booking has been moved to the selected field.";

            // Hoàn phần chênh lệch nếu option rẻ hơn.
            if (difference < 0)
            {
                var refunded = await _closure.RefundAsync(bookingId, -difference,
                    "Replacement field is cheaper - price difference refund",
                    $"recovery-cheaper:{recoveryId}:{optionId}");

                if (!refunded)
                    message += " The price difference refund is being processed.";
            }

            await _closure.TrySendNotificationAsync(
                () => _notificationService.NotifyRecoveryAcceptedAsync(recoveryId),
                "recovery accepted", recoveryId);

            return new RecoveryResultDto
            {
                IsSuccess = true,
                RecoveryId = recoveryId,
                BookingId = bookingId,
                SelectedOptionId = optionId,
                PriceDifference = priceDifference,
                Message = message
            };
        }


        // Tạo options cho booking.

        public async Task<List<RecoveryOptions>> CreateOptionsAsync(
            Guid recoveryId, Bookings booking, Fields originalField, IReadOnlyList<Guid> slotIds,
            DateOnly bookingDate, Dictionary<Guid, double?> ratings)
        {
            var slots = slotIds.ToList();

            // Lọc các field đủ điều kiện.
            var candidates = await FindCandidatesAsync(booking, originalField, slots, bookingDate, ratings);

            // Chấm điểm và xếp hạng.
            var ranked = ScoreAndRank(candidates, originalField.SportCenterId);

            var options = new List<RecoveryOptions>();

            foreach (var candidate in ranked)
            {
                var priceDifference = await _pricingService.CalculateRecoveryDifferenceAsync(
                    booking.FieldId, candidate.Field.Id, slots);
                var option = new RecoveryOptions
                {
                    RecoveryId = recoveryId,
                    FieldId = candidate.Field.Id,
                    OriginalFieldId = booking.FieldId,
                    BookingDate = bookingDate,
                    Price = priceDifference.NewPrice,
                    PriceDifference = priceDifference.Difference,
                    Score = candidate.Score,
                    Status = RecoveryOptionStatus.Available
                };

                foreach (var slotId in slots)
                    option.RecoveryOptionSlots.Add(new RecoveryOptionSlots { SlotId = slotId });

                options.Add(option);
            }

            return options;
        }

        private sealed class RecoveryCandidate
        {
            public Fields Field { get; init; } = null!;
            public decimal SlotPrice { get; init; }
            public double? Rating { get; init; }
            public int Score { get; set; }
        }

        private async Task<List<RecoveryCandidate>> FindCandidatesAsync(
            Bookings booking, Fields originalField, List<Guid> slotIds, DateOnly bookingDate,
            Dictionary<Guid, double?> ratings)
        {
            var candidates = new List<RecoveryCandidate>();

            var fields = await _fieldRepository.GetRecoveryCandidatesAsync(
                originalField.FieldType, bookingDate, slotIds, booking.FieldId, DateTime.UtcNow);

            foreach (var field in fields)
            {
                if (!field.PricePerSlot.HasValue)
                {
                    _logger.LogWarning("Skipping field {FieldId} because its slot price is not set.", field.Id);
                    continue;
                }

                ratings.TryGetValue(field.SportCenterId, out var rating);

                candidates.Add(new RecoveryCandidate
                {
                    Field = field,
                    // Giá hiện tính bằng PricePerSlot nhân số slots.
                    SlotPrice = Round(field.PricePerSlot.Value * slotIds.Count),
                    Rating = rating
                });
            }

            return candidates;
        }

        // Điểm tổng hợp ưu tiên cùng trung tâm, giá thấp và rating cao.
        private List<RecoveryCandidate> ScoreAndRank(List<RecoveryCandidate> candidates, Guid originalCenterId)
        {
            if (candidates.Count == 0)
                return candidates;

            if (_settings.SameCenterWeight < 0 || _settings.PriceWeight < 0 || _settings.QualityWeight < 0)
                throw new InvalidOperationException("Recovery scoring weights must not be negative.");

            var totalWeight = _settings.SameCenterWeight + _settings.PriceWeight + _settings.QualityWeight;

            if (totalWeight <= 0)
                throw new InvalidOperationException("Recovery scoring weights must add up to more than 0.");

            var minPrice = candidates.Min(c => c.SlotPrice);
            var maxPrice = candidates.Max(c => c.SlotPrice);

            foreach (var candidate in candidates)
            {
                var sameCenter = candidate.Field.SportCenterId == originalCenterId ? 1.0 : 0.0;

                var priceScore = maxPrice == minPrice
                    ? 1.0
                    : (double)((maxPrice - candidate.SlotPrice) / (maxPrice - minPrice));

                var quality = candidate.Rating.HasValue
                    ? Math.Clamp(candidate.Rating.Value / 5.0, 0, 1)
                    : Math.Clamp(_settings.DefaultQualityScore, 0, 1);

                var weighted =
                    _settings.SameCenterWeight * sameCenter +
                    _settings.PriceWeight * priceScore +
                    _settings.QualityWeight * quality;

                candidate.Score = (int)Math.Round(100 * weighted / totalWeight);
            }

            return candidates
                .OrderByDescending(c => c.Score)
                .ThenBy(c => c.SlotPrice)
                .ThenBy(c => c.Field.FieldName)
                .Take(Math.Max(1, _settings.MaxOptions))
                .ToList();
        }

        public async Task<Dictionary<Guid, double?>> LoadCenterRatingsAsync()
        {
            var ratings = new Dictionary<Guid, double?>();
            var page = 1;
            var seen = 0;
            int total;

            do
            {
                var (items, totalCount) = await _sportCenterRepository.SearchActiveAsync(null, page, CandidatePageSize);
                var list = items.ToList();

                foreach (var item in list)
                    ratings[item.Center.Id] = item.AverageRating;

                seen += list.Count;
                total = totalCount;
                page++;

                if (list.Count == 0)
                    break;
            }
            while (seen < total);

            return ratings;
        }

        private Task<bool> AreRecoverySlotsAvailableAsync(Guid fieldId, List<Guid> slotIds, DateOnly bookingDate) =>
            _availabilityService.AreSlotsAvailableAsync(
                fieldId, bookingDate.ToDateTime(TimeOnly.MinValue), slotIds);


        private async Task<bool> MarkOptionUnavailableAsync(Guid optionId)
        {
            try
            {
                return await _recoveryRepository.MarkOptionUnavailableAsync(optionId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not mark recovery option {OptionId} unavailable.", optionId);
                return false;
            }
        }

        private static void EnsureRecoveryOwner(BookingRecoveries recovery, Guid userId)
        {
            if (recovery.Booking == null || recovery.Booking.UserId != userId)
                throw new UnauthorizedAccessException("This recovery does not belong to the current user.");
        }

        private static RecoveryResultDto Fail(
            Guid recoveryId, Guid bookingId, string message, RecoveryPriceDifferenceDto? priceDifference = null)
        {
            return new RecoveryResultDto
            {
                IsSuccess = false,
                RecoveryId = recoveryId,
                BookingId = bookingId,
                PriceDifference = priceDifference,
                Message = message
            };
        }

        private static RecoveryPriceDifferenceDto BuildPriceDifference(decimal originalTotal, decimal difference)
        {
            return new RecoveryPriceDifferenceDto
            {
                OriginalPrice = originalTotal,
                NewPrice = Round(originalTotal + difference),
                Difference = difference,
                AdjustmentType = AdjustmentOf(difference)
            };
        }

        private static RecoveryAdjustmentType AdjustmentOf(decimal difference) =>
            difference > 0m
                ? RecoveryAdjustmentType.AdditionalPayment
                : difference < 0m
                    ? RecoveryAdjustmentType.Refund
                    : RecoveryAdjustmentType.None;

        private async Task<RecoveryOptionResponseDto> MapOffersAsync(BookingRecoveries recovery)
        {
            var response = new RecoveryOptionResponseDto
            {
                RecoveryId = recovery.Id,
                BookingId = recovery.BookingId,
                Reason = recovery.Reason,
                Status = recovery.Status,
                ExpiresAt = recovery.ExpiresAt
            };

            var expired = recovery.ExpiresAt.HasValue && recovery.ExpiresAt.Value <= DateTime.UtcNow;
            var awaitingConfirmation =
                recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation;

            // Chỉ hiển thị options của offer còn hiệu lực.
            if (!IsOpen(recovery) || (expired && !awaitingConfirmation))
                return response;

            var fallbackDate = recovery.Booking?.BookingDate ?? DateOnly.MinValue;

            var visibleOptions = recovery.RecoveryOptions
                .Where(o => (!expired && o.Status == RecoveryOptionStatus.Available)
                    || (awaitingConfirmation && o.Status == RecoveryOptionStatus.Selected))
                .OrderByDescending(o => o.Score)
                .ThenBy(o => o.Price)
                .ToList();

            var selectedPaymentIds = visibleOptions
                .Where(option => option.Status == RecoveryOptionStatus.Selected && option.PendingPaymentId.HasValue)
                .Select(option => option.PendingPaymentId!.Value)
                .ToList();
            var paymentStatuses = selectedPaymentIds.Count == 0
                ? new Dictionary<Guid, PaymentStatus>()
                : await _context.Payments
                    .AsNoTracking()
                    .Where(payment => selectedPaymentIds.Contains(payment.Id))
                    .ToDictionaryAsync(payment => payment.Id, payment => payment.Status);

            response.Options = visibleOptions
                .Select(o =>
                {
                    var difference = Round(o.PriceDifference);
                    var paymentId = o.Status == RecoveryOptionStatus.Selected ? o.PendingPaymentId : null;

                    return new RecoveryOptionDto
                    {
                        OptionId = o.Id,
                        PaymentId = paymentId,
                        PaymentStatus = paymentId.HasValue && paymentStatuses.TryGetValue(paymentId.Value, out var status)
                            ? status
                            : null,
                        FieldId = o.FieldId,
                        FieldName = o.Field?.FieldName ?? string.Empty,
                        SportCenterId = o.Field?.SportCenterId ?? Guid.Empty,
                        SportCenterName = o.Field?.SportCenter?.CenterName ?? string.Empty,
                        BookingDate = o.BookingDate ?? fallbackDate,
                        TimeSlotIds = o.RecoveryOptionSlots.Select(s => s.SlotId).ToList(),
                        Price = o.Price,
                        PriceDifference = difference,
                        AdjustmentType = AdjustmentOf(difference),
                        Score = o.Score
                    };
                })
                .ToList();

            return response;
        }
    }
}
