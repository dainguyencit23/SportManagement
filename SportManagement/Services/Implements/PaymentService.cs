using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportManagement.Data;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Payments.Gateway;
using SportManagement.DTOs.Payments.Responses;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

/// <summary>Implements VNPay payment creation, callback processing, expiry, and transaction reads.</summary>
public sealed class PaymentService : IPaymentService
{
    // ASSUMPTION: Seven days covers delayed gateway success notifications while bounding recurring sweep work.
    private const int SuccessfulPaymentSweepLookbackDays = 7;
    private const int SuccessfulPaymentSweepBatchSize = 100;
    private const int SuccessfulPaymentSweepMaximumBatches = 50;

    private readonly AppDbContext _context;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IBookingService _bookingService;
    private readonly IRefundService _refundService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<PaymentService> _logger;
    private readonly PaymentOptions _options;

    /// <summary>Initializes the payment service with database, gateway, booking, refund, notification, and payment settings.</summary>
    /// <param name="context">The application database context.</param>
    /// <param name="paymentGateway">The payment gateway adapter.</param>
    /// <param name="bookingService">The booking service used to confirm successful payments.</param>
    /// <param name="refundService">The refund service used for payments received after booking cancellation or expiry.</param>
    /// <param name="notificationService">The notification service.</param>
    /// <param name="options">The configured payment expiry options.</param>
    /// <param name="logger">The service logger.</param>
    public PaymentService(
        AppDbContext context,
        IUnitOfWork unitOfWork,
        IPaymentGateway paymentGateway,
        IBookingService bookingService,
        IRefundService refundService,
        INotificationService notificationService,
        IOptions<PaymentOptions> options,
        ILogger<PaymentService> logger)
    {
        _context = context;
        _unitOfWork = unitOfWork;
        _paymentGateway = paymentGateway;
        _bookingService = bookingService;
        _refundService = refundService;
        _notificationService = notificationService;
        _logger = logger;
        _options = options?.Value ?? throw new InvalidOperationException("Payment configuration is required.");
        _options.Validate();
    }

    /// <inheritdoc />
    public async Task<CreatePaymentResponseDto> CreatePaymentAsync(
        Guid bookingId,
        Guid userId,
        PaymentMethod method,
        string clientIp)
    {
        ValidateId(bookingId, nameof(bookingId));
        ValidateId(userId, nameof(userId));
        if (method != PaymentMethod.VNPay)
            throw new InvalidOperationException("Only VNPay payments are supported in this batch.");
        if (string.IsNullOrWhiteSpace(clientIp))
            throw new ArgumentException("A client IP address is required.", nameof(clientIp));

        var payment = await ExecuteSerializableTransactionAsync(async () =>
        {
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(item => item.Id == bookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            if (booking.UserId != userId)
                throw new UnauthorizedAccessException("Only the booking's player can create its payment.");
            if (booking.Status != BookingStatus.Pending)
                throw new InvalidOperationException("Only Pending bookings can be paid.");
            if (booking.TotalPrice <= 0m)
                throw new InvalidOperationException("The booking must have a positive total price before payment.");
            // ASSUMPTION: prices must be whole VND.
            if (decimal.Truncate(booking.TotalPrice) != booking.TotalPrice)
                throw new InvalidOperationException("The booking total price must be a whole amount of VND.");

            var hasSucceededPayment = await _context.Payments
                .AnyAsync(item => item.BookingId == bookingId
                    && item.RecoveryOptionId == null
                    && item.Status == PaymentStatus.Succeeded);
            if (hasSucceededPayment)
                throw new InvalidOperationException("The booking already has a successful payment.");

            var now = DateTime.UtcNow;
            // RULE: Reuse an unexpired Pending VNPay payment only when its amount matches the booking's current total.
            var pendingPayment = await _context.Payments
                .Where(item => item.BookingId == bookingId
                    && item.RecoveryOptionId == null
                    && item.PaymentMethod == PaymentMethod.VNPay
                    && item.Status == PaymentStatus.Pending
                    && item.Amount == booking.TotalPrice
                    && item.ExpiresAt > now)
                .OrderByDescending(item => item.CreatedAt)
                .FirstOrDefaultAsync();

            if (pendingPayment != null)
                return pendingPayment;

            var createdAt = TruncateToWholeSeconds(DateTime.UtcNow);
            var newPayment = new Payments
            {
                BookingId = bookingId,
                Amount = booking.TotalPrice,
                PaymentMethod = PaymentMethod.VNPay,
                Status = PaymentStatus.Pending,
                CreatedAt = createdAt,
                ExpiresAt = createdAt.AddMinutes(_options.PaymentExpiryMinutes)
            };
            await _context.Payments.AddAsync(newPayment);
            await _context.SaveChangesAsync();
            return newPayment;
        });

        var createdAtUtc = AsUtc(payment.CreatedAt
            ?? throw new InvalidOperationException("The payment creation timestamp is missing."));
        var expiresAtUtc = AsUtc(payment.ExpiresAt
            ?? throw new InvalidOperationException("The payment expiry timestamp is missing."));
        var gatewayResult = await _paymentGateway.CreatePaymentAsync(new GatewayPaymentRequest
        {
            PaymentId = payment.Id,
            Amount = payment.Amount,
            OrderInfo = $"Booking payment {payment.BookingId}",
            ClientIp = clientIp,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc
        });

        return new CreatePaymentResponseDto
        {
            Payment = MapToPaymentResponse(payment),
            PaymentUrl = gatewayResult.PaymentUrl
        };
    }

    public async Task<CreatePaymentResponseDto> CreateRecoveryPaymentAsync(
        Guid recoveryId,
        Guid optionId,
        Guid userId,
        string clientIp)
    {
        ValidateId(recoveryId, nameof(recoveryId));
        ValidateId(optionId, nameof(optionId));
        ValidateId(userId, nameof(userId));
        if (string.IsNullOrWhiteSpace(clientIp))
            throw new ArgumentException("A client IP address is required.", nameof(clientIp));

        var payment = await ExecuteSerializableTransactionAsync(async () =>
        {
            var recovery = await _context.BookingRecoveries
                .Include(item => item.Booking)
                .Include(item => item.RecoveryOptions)
                .FirstOrDefaultAsync(item => item.Id == recoveryId)
                ?? throw new KeyNotFoundException("Recovery not found.");
            if (recovery.Booking == null || recovery.Booking.UserId != userId)
                throw new UnauthorizedAccessException("Only the booking's player can pay for its recovery option.");
            if (recovery.Status != BookingRecoveryStatus.AwaitingUserConfirmation)
                throw new InvalidOperationException("The recovery option is not currently claimed for payment.");
            if (recovery.Booking.Status is not (BookingStatus.Confirmed or BookingStatus.RecoveryRequired))
                throw new InvalidOperationException("The booking is no longer eligible for recovery.");

            var option = recovery.RecoveryOptions.FirstOrDefault(item => item.Id == optionId)
                ?? throw new KeyNotFoundException("The recovery option was not found.");
            if (recovery.Booking.FieldId != option.OriginalFieldId)
                throw new InvalidOperationException("The booking has already changed fields.");
            if (option.Status != RecoveryOptionStatus.Selected)
                throw new InvalidOperationException("The recovery option is no longer available.");

            var amount = option.PriceDifference;
            if (amount <= 0m || decimal.Truncate(amount) != amount)
                throw new InvalidOperationException("A recovery payment must be a positive whole amount of VND.");

            var now = DateTime.UtcNow;
            var recoveryExpiresAt = recovery.ExpiresAt
                ?? throw new InvalidOperationException("The recovery offer does not have an expiry time.");
            Payments? claimedPayment = null;
            if (option.PendingPaymentId.HasValue)
            {
                claimedPayment = await _context.Payments
                    .FirstOrDefaultAsync(item => item.Id == option.PendingPaymentId.Value);
            }

            if (claimedPayment?.Status is PaymentStatus.Succeeded or PaymentStatus.Processing)
                return claimedPayment;

            if (recoveryExpiresAt <= now)
                throw new InvalidOperationException("The recovery offer has expired.");

            await _context.Payments
                .Where(item => item.RecoveryOptionId == optionId
                    && item.Status == PaymentStatus.Pending
                    && item.ExpiresAt <= now)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, PaymentStatus.Expired));

            if (claimedPayment != null
                && claimedPayment.Status == PaymentStatus.Pending
                && claimedPayment.ExpiresAt > now
                && claimedPayment.ExpiresAt <= recoveryExpiresAt)
            {
                return claimedPayment;
            }
            if (claimedPayment?.Status == PaymentStatus.Pending
                && claimedPayment.ExpiresAt > recoveryExpiresAt)
            {
                throw new InvalidOperationException("The existing recovery payment expires after the recovery offer.");
            }

            var existing = await _context.Payments
                .Where(item => item.RecoveryOptionId == optionId
                    && item.Status == PaymentStatus.Pending
                    && item.Amount == amount
                    && item.ExpiresAt > now
                    && item.ExpiresAt <= recoveryExpiresAt)
                .OrderByDescending(item => item.CreatedAt)
                .FirstOrDefaultAsync();
            if (existing != null)
            {
                var linked = await _context.RecoveryOptions
                    .Where(item => item.Id == optionId
                        && item.RecoveryId == recoveryId
                        && item.Status == RecoveryOptionStatus.Selected)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(item => item.PendingPaymentId, (Guid?)existing.Id));
                if (linked != 1)
                    throw new InvalidOperationException("The selected recovery option changed while the payment was being linked.");
                return existing;
            }

            var createdAt = TruncateToWholeSeconds(now);
            var expiresAt = createdAt.AddMinutes(_options.PaymentExpiryMinutes);
            if (expiresAt > recoveryExpiresAt)
                expiresAt = recoveryExpiresAt;
            if (expiresAt <= createdAt)
                throw new InvalidOperationException("The recovery offer expires too soon to create a payment.");

            var newPayment = new Payments
            {
                BookingId = recovery.BookingId,
                RecoveryOptionId = optionId,
                Amount = amount,
                PaymentMethod = PaymentMethod.VNPay,
                Status = PaymentStatus.Pending,
                CreatedAt = createdAt,
                ExpiresAt = expiresAt
            };
            await _context.Payments.AddAsync(newPayment);
            await _context.SaveChangesAsync();
            var createdOptionLink = await _context.RecoveryOptions
                .Where(item => item.Id == optionId
                    && item.RecoveryId == recoveryId
                    && item.Status == RecoveryOptionStatus.Selected)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.PendingPaymentId, (Guid?)newPayment.Id));
            if (createdOptionLink != 1)
                throw new InvalidOperationException("The selected recovery option changed while the payment was being created.");
            return newPayment;
        });

        if (payment.Status is PaymentStatus.Succeeded or PaymentStatus.Processing)
        {
            return new CreatePaymentResponseDto
            {
                Payment = MapToPaymentResponse(payment),
                PaymentUrl = null
            };
        }

        var createdAtUtc = AsUtc(payment.CreatedAt
            ?? throw new InvalidOperationException("The payment creation timestamp is missing."));
        var expiresAtUtc = AsUtc(payment.ExpiresAt
            ?? throw new InvalidOperationException("The payment expiry timestamp is missing."));
        var gatewayResult = await _paymentGateway.CreatePaymentAsync(new GatewayPaymentRequest
        {
            PaymentId = payment.Id,
            Amount = payment.Amount,
            OrderInfo = $"Recovery payment {payment.RecoveryOptionId}",
            ClientIp = clientIp,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc
        });

        return new CreatePaymentResponseDto
        {
            Payment = MapToPaymentResponse(payment),
            PaymentUrl = gatewayResult.PaymentUrl
        };
    }

    /// <inheritdoc />
    public async Task<PaymentCallbackResultDto> HandleGatewayCallbackAsync(
        IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        // ASSUMPTION: the controller must reject duplicate keys before building the dictionary.

        GatewayCallbackResult callback;
        try
        {
            callback = await _paymentGateway.VerifyCallbackAsync(parameters);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Gateway callback verification failed.");
            return CallbackResult(PaymentCallbackOutcome.Error, null, null, null, "The gateway callback could not be verified.");
        }

        if (!callback.IsSignatureValid)
            return CallbackResult(PaymentCallbackOutcome.InvalidSignature, null, null, null, "The gateway callback signature is invalid.");
        if (string.IsNullOrWhiteSpace(callback.MerchantReference)
            || !Guid.TryParseExact(callback.MerchantReference, "N", out var paymentId))
        {
            return CallbackResult(
                PaymentCallbackOutcome.OrderNotFoundOrInvalidMerchantReference,
                null,
                null,
                callback.ResponseCode,
                "The merchant reference is invalid.");
        }

        var decision = await ExecuteSerializableTransactionAsync(async () =>
        {
            var payment = await _context.Payments.FirstOrDefaultAsync(item => item.Id == paymentId);
            if (payment == null)
            {
                return new CallbackDecision(CallbackResult(
                    PaymentCallbackOutcome.OrderNotFoundOrInvalidMerchantReference,
                    null,
                    null,
                    callback.ResponseCode,
                    "The payment was not found."), false, false, false);
            }

            var currentStatus = payment.Status;
            if (currentStatus is PaymentStatus.Succeeded or PaymentStatus.Failed)
            {
                var retryConfirmation = currentStatus == PaymentStatus.Succeeded
                    && callback.IsSuccess
                    && callback.Amount == payment.Amount;
                return new CallbackDecision(CallbackResult(
                    PaymentCallbackOutcome.AlreadyProcessed,
                    payment.Id,
                    currentStatus,
                    payment.GatewayResponseCode,
                    "The payment callback was already processed."), false, false, retryConfirmation);
            }

            if (currentStatus == PaymentStatus.Expired && !callback.IsSuccess)
            {
                return new CallbackDecision(CallbackResult(
                    PaymentCallbackOutcome.AlreadyProcessed,
                    payment.Id,
                    currentStatus,
                    payment.GatewayResponseCode,
                    "A failure callback for an expired payment was ignored."), false, false, false);
            }

            if (currentStatus is not (PaymentStatus.Pending or PaymentStatus.Expired))
            {
                return new CallbackDecision(CallbackResult(
                    PaymentCallbackOutcome.Error,
                    payment.Id,
                    currentStatus,
                    payment.GatewayResponseCode,
                    "The payment is not in a callback-eligible state."), false, false, false);
            }

            if (callback.Amount != payment.Amount)
            {
                return new CallbackDecision(CallbackResult(
                    PaymentCallbackOutcome.AmountMismatch,
                    payment.Id,
                    currentStatus,
                    payment.GatewayResponseCode,
                    "The callback amount does not match the stored payment amount."), false, false, false);
            }

            if (callback.IsSuccess)
            {
                var anotherSucceededPayment = await _context.Payments.AnyAsync(item =>
                    item.BookingId == payment.BookingId
                    && item.Id != payment.Id
                    && item.RecoveryOptionId == null
                    && item.Status == PaymentStatus.Succeeded);
                if (payment.RecoveryOptionId == null && anotherSucceededPayment)
                {
                    // TEAM-DECISION: D21 keeps one Succeeded payment per booking; the duplicate charge is traced, not recorded as Succeeded.
                    payment.GatewayTransactionNo = callback.GatewayTransactionNo;
                    payment.GatewayResponseCode = callback.ResponseCode;
                    await _context.SaveChangesAsync();
                    _logger.LogError(
                        "Customer was charged for payment {PaymentId} on booking {BookingId} for amount {Amount}; gateway transaction {GatewayTransactionNo}, response code {ResponseCode}. A manual refund at the gateway is needed.",
                        payment.Id,
                        payment.BookingId,
                        callback.Amount,
                        callback.GatewayTransactionNo,
                        callback.ResponseCode);
                    return new CallbackDecision(CallbackResult(
                        PaymentCallbackOutcome.Error,
                        payment.Id,
                        currentStatus,
                        payment.GatewayResponseCode,
                        "The booking already has another successful payment."), false, false, false);
                }

                payment.Status = PaymentStatus.Succeeded;
                payment.PaidAt = callback.PaidAtUtc.HasValue ? AsUtc(callback.PaidAtUtc.Value) : DateTime.UtcNow;
                payment.GatewayTransactionNo = callback.GatewayTransactionNo;
                payment.GatewayResponseCode = callback.ResponseCode;
                await _context.SaveChangesAsync();
                return new CallbackDecision(CallbackResult(
                    PaymentCallbackOutcome.Processed,
                    payment.Id,
                    PaymentStatus.Succeeded,
                    callback.ResponseCode,
                    "The payment succeeded."), true, false, false);
            }

            payment.Status = PaymentStatus.Failed;
            payment.GatewayResponseCode = callback.ResponseCode;
            await _context.SaveChangesAsync();
            return new CallbackDecision(CallbackResult(
                PaymentCallbackOutcome.Processed,
                payment.Id,
                PaymentStatus.Failed,
                callback.ResponseCode,
                "The payment failed."), false, true, false);
        });

        if (decision.RetryConfirmation || decision.ApplySuccess)
        {
            // ASSUMPTION: success side effects run only after the payment-state transaction has committed.
            if (!await RunSuccessSideEffectsAsync(
                    decision.Result.PaymentId!.Value,
                    decision.ApplySuccess))
            {
                return CallbackResult(
                    PaymentCallbackOutcome.Error,
                    decision.Result.PaymentId,
                    PaymentStatus.Succeeded,
                    decision.Result.GatewayResponseCode,
                    "The successful payment could not be fully resolved.");
            }
        }
        if (decision.NotifyFailure)
            await NotifySafelyAsync(
                () => _notificationService.NotifyPaymentFailedAsync(decision.Result.PaymentId!.Value),
                "payment failed",
                decision.Result.PaymentId!.Value);

        return decision.Result;
    }

    /// <inheritdoc />
    public async Task<int> ExpirePendingAsync()
    {
        var now = DateTime.UtcNow;
        var paymentIds = await _context.Payments
            .AsNoTracking()
            .Where(item => item.PaymentMethod == PaymentMethod.VNPay
                && item.Status == PaymentStatus.Pending
                && item.ExpiresAt.HasValue
                && item.ExpiresAt.Value <= now)
            .Select(item => item.Id)
            .ToListAsync();

        var changedCount = 0;
        foreach (var paymentId in paymentIds)
        {
            Guid? bookingId = null;
            try
            {
                var payment = await _context.Payments.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Id == paymentId);
                if (payment == null)
                    continue;
                bookingId = payment.BookingId;
                if (payment.Status != PaymentStatus.Pending
                    || !payment.ExpiresAt.HasValue
                    || payment.ExpiresAt.Value > DateTime.UtcNow)
                {
                    continue;
                }
                var paymentCreatedAt = payment.CreatedAt;
                if (!paymentCreatedAt.HasValue)
                {
                    _logger.LogError("Overdue payment {PaymentId} is missing required gateway query data; it was skipped.", paymentId);
                    continue;
                }

                GatewayTransactionResult queryResult;
                try
                {
                    queryResult = await _paymentGateway.QueryAsync(new GatewayQueryRequest
                    {
                        MerchantReference = payment.Id.ToString("N"),
                        TransactionDateUtc = AsUtc(paymentCreatedAt.Value)
                    });
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Gateway query failed for overdue payment {PaymentId}; it was skipped.", paymentId);
                    continue;
                }

                switch (queryResult.Status)
                {
                    case GatewayTransactionStatus.Succeeded:
                        if (queryResult.Amount != payment.Amount)
                        {
                            _logger.LogError("Gateway amount for overdue payment {PaymentId} did not match the stored amount; it was left unchanged.", paymentId);
                            break;
                        }
                        if (await ApplySuccessfulPaymentAsync(
                            paymentId,
                            queryResult.PaidAtUtc,
                            queryResult.GatewayTransactionNo,
                            queryResult.ResponseCode,
                            allowExpired: true))
                        {
                            changedCount++;
                            if (!await RunSuccessSideEffectsAsync(paymentId, notifyPaymentCompleted: true, logFailures: false))
                            {
                                _logger.LogWarning(
                                    "Payment {PaymentId} succeeded but booking {BookingId} remains unresolved; it will be retried by the self-healing sweep.",
                                    paymentId,
                                    bookingId);
                            }
                        }
                        break;

                    case GatewayTransactionStatus.Failed:
                        if (await ApplyFailedPaymentAsync(paymentId, queryResult.ResponseCode))
                        {
                            changedCount++;
                            await NotifySafelyAsync(
                                () => _notificationService.NotifyPaymentFailedAsync(paymentId),
                                "payment failed",
                                paymentId);
                        }
                        break;

                    case GatewayTransactionStatus.Pending:
                        _logger.LogDebug(
                            "Gateway payment {PaymentId} is still Pending after its payment window; leaving it unresolved for reconciliation.",
                            paymentId);
                        break;

                    case GatewayTransactionStatus.NotFound:
                        if (await ApplyExpiredPaymentAsync(paymentId))
                            changedCount++;
                        break;

                    default:
                        _logger.LogError("Gateway returned unknown query status for payment {PaymentId}; it was skipped.", paymentId);
                        break;
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Expiry processing failed for payment {PaymentId} and booking {BookingId}; continuing to the next item.",
                    paymentId,
                    bookingId);
            }
        }

        await RunSuccessfulPaymentSelfHealingSweepAsync();
        return changedCount;
    }

    private async Task<int> RunSuccessfulPaymentSelfHealingSweepAsync()
    {
        var now = DateTime.UtcNow;
        var cutoff = now.AddDays(-SuccessfulPaymentSweepLookbackDays);
        var lastProcessedId = Guid.Empty;
        var batchCount = 0;
        var resolvedCount = 0;

        // TEAM-DECISION: D45 periodically retries recent successful payments whose booking side effects remain unresolved.
        // RULE: Late-payment sweep candidates must have no refund rows for the booking, regardless of refund status.
        // RULE: D24 refunds are VNPay-only, so the sweep does not retry unsupported payments.
        while (batchCount < SuccessfulPaymentSweepMaximumBatches)
        {
            List<(Guid PaymentId, Guid BookingId)> candidates;
            try
            {
                var rows = await _context.Payments
                    .AsNoTracking()
                    .Where(payment => payment.Status == PaymentStatus.Succeeded
                        && payment.PaidAt.HasValue
                        && payment.PaidAt.Value >= cutoff
                        && payment.PaidAt.Value <= now
                        && payment.RecoveryOptionId == null
                        && payment.Id.CompareTo(lastProcessedId) > 0
                        && payment.Booking != null
                        && (payment.Booking.Status == BookingStatus.Pending
                            || (payment.PaymentMethod == PaymentMethod.VNPay
                                && (payment.Booking.Status == BookingStatus.Cancelled
                                    || payment.Booking.Status == BookingStatus.Expired)
                                && !_context.Refunds.Any(refund => refund.Payment != null
                                    && refund.Payment.BookingId == payment.BookingId))))
                    .OrderBy(payment => payment.Id)
                    .Select(payment => new { payment.Id, payment.BookingId })
                    .Take(SuccessfulPaymentSweepBatchSize)
                    .ToListAsync();
                candidates = rows
                    .Select(payment => (PaymentId: payment.Id, BookingId: payment.BookingId))
                    .ToList();
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "The successful-payment self-healing sweep query failed.");
                break;
            }

            if (candidates.Count == 0)
                break;

            batchCount++;
            foreach (var candidate in candidates)
            {
                var paymentId = candidate.PaymentId;
                var bookingId = candidate.BookingId;
                lastProcessedId = paymentId;
                try
                {
                    if (await RunSuccessSideEffectsAsync(
                        paymentId,
                        notifyPaymentCompleted: false,
                        logFailures: false))
                    {
                        resolvedCount++;
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Self-healing could not resolve payment {PaymentId} and booking {BookingId}; it will be retried on the next run.",
                            paymentId,
                            bookingId);
                    }
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(
                        exception,
                        "Self-healing failed for payment {PaymentId} and booking {BookingId}; it will be retried on the next run.",
                        paymentId,
                        bookingId);
                }
            }

            if (candidates.Count < SuccessfulPaymentSweepBatchSize)
                break;
        }

        if (resolvedCount > 0)
        {
            _logger.LogInformation("Successful-payment self-healing resolved {Count} payments.", resolvedCount);
        }
        else
        {
            _logger.LogDebug("Successful-payment self-healing resolved no payments.");
        }

        return resolvedCount;
    }

    /// <inheritdoc />
    public async Task<PaymentResponseDto> GetByIdAsync(Guid paymentId, Guid requesterId)
    {
        ValidateId(paymentId, nameof(paymentId));
        ValidateId(requesterId, nameof(requesterId));

        var payment = await _context.Payments
            .AsNoTracking()
            .Include(item => item.Booking)
                .ThenInclude(booking => booking!.Field)
                    .ThenInclude(field => field!.SportCenter)
            .FirstOrDefaultAsync(item => item.Id == paymentId)
            ?? throw new KeyNotFoundException("Payment not found.");
        EnsureBookingAccess(payment.Booking, requesterId);
        return MapToPaymentResponse(payment);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PaymentResponseDto>> GetByBookingIdAsync(Guid bookingId, Guid requesterId)
    {
        ValidateId(bookingId, nameof(bookingId));
        ValidateId(requesterId, nameof(requesterId));

        var booking = await _context.Bookings
            .AsNoTracking()
            .Include(item => item.Field)
                .ThenInclude(field => field!.SportCenter)
            .FirstOrDefaultAsync(item => item.Id == bookingId)
            ?? throw new KeyNotFoundException("Booking not found.");
        EnsureBookingAccess(booking, requesterId);

        var payments = await _context.Payments
            .AsNoTracking()
            .Where(item => item.BookingId == bookingId)
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .ToListAsync();
        return payments.Select(MapToPaymentResponse).ToList();
    }

    /// <inheritdoc />
    public async Task<PagedResultDto<TransactionHistoryRowDto>> GetTransactionHistoryAsync(
        Guid userId,
        PaginationParams pagination)
    {
        ValidateId(userId, nameof(userId));
        ArgumentNullException.ThrowIfNull(pagination);

        var paymentRows = _context.Payments
            .AsNoTracking()
            .Where(item => item.Booking != null && item.Booking.UserId == userId)
            .Select(item => new TransactionHistoryRowDto
            {
                TransactionId = item.Id,
                BookingId = item.BookingId,
                PaymentId = item.Id,
                RowType = "Payment",
                Amount = item.Amount,
                Status = (int)item.Status,
                CreatedAt = item.CreatedAt ?? DateTime.MinValue,
                GatewayTransactionNo = item.GatewayTransactionNo,
                GatewayResponseCode = item.GatewayResponseCode
            });

        var refundRows = _context.Refunds
            .AsNoTracking()
            .Where(item => item.Payment != null
                && item.Payment.Booking != null
                && item.Payment.Booking.UserId == userId)
            .Select(item => new TransactionHistoryRowDto
            {
                TransactionId = item.Id,
                BookingId = item.Payment!.BookingId,
                PaymentId = item.PaymentId,
                RowType = "Refund",
                Amount = item.Amount,
                Status = (int)item.Status,
                CreatedAt = item.CreatedAt,
                GatewayTransactionNo = item.GatewayTransactionNo,
                GatewayResponseCode = item.GatewayResponseCode
            });

        // RULE: Keep both projections and their Concat in SQL; do not materialize either source before paging.
        var rows = paymentRows.Concat(refundRows);
        var totalCount = await rows.CountAsync();
        var items = await rows
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.TransactionId)
            .Skip((pagination.PageNumber - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync();

        return new PagedResultDto<TransactionHistoryRowDto>(
            items,
            totalCount,
            pagination.PageNumber,
            pagination.PageSize);
    }

    private async Task<bool> ApplySuccessfulPaymentAsync(
        Guid paymentId,
        DateTime? paidAtUtc,
        string? gatewayTransactionNo,
        string? responseCode,
        bool allowExpired)
    {
        var applied = await ExecuteSerializableTransactionAsync(async () =>
        {
            var payment = await _context.Payments.FirstOrDefaultAsync(item => item.Id == paymentId);
            if (payment == null)
                return false;

            var eligible = payment.Status == PaymentStatus.Pending
                || (allowExpired && payment.Status == PaymentStatus.Expired);
            if (!eligible)
                return false;

            var hasOtherSucceededPayment = payment.RecoveryOptionId == null
                && await _context.Payments.AnyAsync(item =>
                    item.BookingId == payment.BookingId
                    && item.Id != payment.Id
                    && item.RecoveryOptionId == null
                    && item.Status == PaymentStatus.Succeeded);
            if (hasOtherSucceededPayment)
            {
                // TEAM-DECISION: D21 keeps one Succeeded payment per booking; the duplicate charge is traced, not recorded as Succeeded.
                payment.GatewayTransactionNo = gatewayTransactionNo;
                payment.GatewayResponseCode = responseCode;
                await _context.SaveChangesAsync();
                _logger.LogError(
                    "Customer was charged for payment {PaymentId} on booking {BookingId} for amount {Amount}; gateway transaction {GatewayTransactionNo}, response code {ResponseCode}. A manual refund at the gateway is needed.",
                    payment.Id,
                    payment.BookingId,
                    payment.Amount,
                    gatewayTransactionNo,
                    responseCode);
                return false;
            }

            payment.Status = PaymentStatus.Succeeded;
            payment.PaidAt = paidAtUtc.HasValue ? AsUtc(paidAtUtc.Value) : DateTime.UtcNow;
            payment.GatewayTransactionNo = gatewayTransactionNo;
            payment.GatewayResponseCode = responseCode;
            await _context.SaveChangesAsync();
            return true;
        });

        return applied;
    }

    private async Task<bool> ApplyFailedPaymentAsync(Guid paymentId, string? responseCode)
    {
        return await ExecuteSerializableTransactionAsync(async () =>
        {
            var payment = await _context.Payments.FirstOrDefaultAsync(item => item.Id == paymentId);
            if (payment == null || payment.Status != PaymentStatus.Pending)
                return false;

            payment.Status = PaymentStatus.Failed;
            payment.GatewayResponseCode = responseCode;
            await _context.SaveChangesAsync();
            return true;
        });
    }

    private async Task<bool> ApplyExpiredPaymentAsync(Guid paymentId)
    {
        return await ExecuteSerializableTransactionAsync(async () =>
        {
            var payment = await _context.Payments.FirstOrDefaultAsync(item => item.Id == paymentId);
            if (payment == null || payment.Status != PaymentStatus.Pending)
                return false;

            payment.Status = PaymentStatus.Expired;
            await _context.SaveChangesAsync();
            return true;
        });
    }

    private async Task<bool> RunSuccessSideEffectsAsync(
        Guid paymentId,
        bool notifyPaymentCompleted,
        bool logFailures = true)
    {
        var isRecoveryPayment = await _context.Payments
            .AsNoTracking()
            .AnyAsync(item => item.Id == paymentId && item.RecoveryOptionId != null);
        if (isRecoveryPayment)
            return true;

        var (bookingId, bookingStatus) = await GetBookingStateForPaymentAsync(paymentId);
        if (IsLatePaymentBookingStatus(bookingStatus))
            return await TryCreateLatePaymentRefundAsync(bookingId, paymentId, logFailures);

        var confirmationSucceeded = await TryConfirmBookingAsync(paymentId, logFailures);
        var isResolved = confirmationSucceeded
            || bookingStatus is BookingStatus.Confirmed or BookingStatus.Completed;
        if (bookingStatus == BookingStatus.Pending && !confirmationSucceeded)
        {
            // TEAM-DECISION: D45 preserves one D41 status recheck after failed confirmation to catch a concurrent cancellation or expiry.
            var (reloadedBookingId, reloadedStatus) = await GetBookingStateForPaymentAsync(paymentId);
            if (IsLatePaymentBookingStatus(reloadedStatus))
                return await TryCreateLatePaymentRefundAsync(reloadedBookingId, paymentId, logFailures);
            isResolved = reloadedStatus is BookingStatus.Confirmed or BookingStatus.Completed;
        }

        // RULE: A failed confirmation that leaves the booking Pending must remain retryable and must not notify success.
        if (!isResolved)
            return false;

        if (notifyPaymentCompleted)
        {
            await NotifySafelyAsync(
                () => _notificationService.NotifyPaymentCompletedAsync(paymentId),
                "payment completed",
                paymentId);
        }

        return true;
    }

    private async Task<(Guid BookingId, BookingStatus? Status)> GetBookingStateForPaymentAsync(Guid paymentId)
    {
        var bookingId = await _context.Payments
            .AsNoTracking()
            .Where(item => item.Id == paymentId)
            .Select(item => item.BookingId)
            .FirstOrDefaultAsync();
        if (bookingId == Guid.Empty)
            return (Guid.Empty, null);

        var status = await _context.Bookings
            .AsNoTracking()
            .Where(item => item.Id == bookingId)
            .Select(item => (BookingStatus?)item.Status)
            .FirstOrDefaultAsync();
        return (bookingId, status);
    }

    private static bool IsLatePaymentBookingStatus(BookingStatus? status)
    {
        return status is BookingStatus.Cancelled or BookingStatus.Expired;
    }

    private async Task<bool> TryCreateLatePaymentRefundAsync(Guid bookingId, Guid paymentId, bool logFailure = true)
    {
        try
        {
            // RULE: NetPaid <= 0 means the late payment has already been fully accounted for by existing refunds.
            var netPaid = await _refundService.GetNetPaidAsync(bookingId);
            if (netPaid <= 0m)
                return true;

            // TEAM-DECISION: D41 refunds the full remaining NetPaid amount for a late payment without a player initiator.
            await _refundService.CreateAsync(null, new CreateRefundRequestDto
            {
                BookingId = bookingId,
                InitiatorType = RefundInitiatorType.LatePayment,
                Reason = "Payment received after the booking was cancelled or expired."
            });
            return true;
        }
        catch (Exception exception)
        {
            if (logFailure)
            {
                _logger.LogCritical(
                    exception,
                    "Failed to create a late-payment refund for booking {BookingId} and payment {PaymentId}.",
                    bookingId,
                    paymentId);
            }
            return false;
        }
    }

    private async Task<bool> TryConfirmBookingAsync(Guid paymentId, bool logFailure = true)
    {
        try
        {
            var bookingId = await _context.Payments
                .AsNoTracking()
                .Where(item => item.Id == paymentId)
                .Select(item => item.BookingId)
                .FirstOrDefaultAsync();
            if (bookingId == Guid.Empty)
                throw new KeyNotFoundException("The successful payment's booking could not be determined.");
            await _bookingService.ConfirmAfterPaymentAsync(bookingId);
            return true;
        }
        catch (Exception exception)
        {
            if (logFailure)
                _logger.LogError(exception, "Payment {PaymentId} succeeded, but its booking could not be confirmed.", paymentId);
            return false;
        }
    }

    private Task NotifySafelyAsync(Func<Task> notification, string eventName, Guid paymentId) =>
        ServiceExecutionHelpers.TrySendNotificationAsync(
            _logger, notification, eventName, "payment", paymentId, LogLevel.Error);

    private Task<T> ExecuteSerializableTransactionAsync<T>(Func<Task<T>> operation) =>
        ServiceExecutionHelpers.ExecuteSerializableTransactionAsync(
            _unitOfWork, operation, "payment");

    private static PaymentResponseDto MapToPaymentResponse(Payments payment)
    {
        return new PaymentResponseDto
        {
            Id = payment.Id,
            BookingId = payment.BookingId,
            Amount = payment.Amount,
            PaymentMethod = payment.PaymentMethod,
            Status = payment.Status,
            PaidAt = payment.PaidAt,
            CreatedAt = payment.CreatedAt.HasValue ? AsUtc(payment.CreatedAt.Value) : DateTime.MinValue,
            ExpiresAt = payment.ExpiresAt.HasValue ? AsUtc(payment.ExpiresAt.Value) : null,
            GatewayTransactionNo = payment.GatewayTransactionNo,
            GatewayResponseCode = payment.GatewayResponseCode,
            RecoveryOptionId = payment.RecoveryOptionId
        };
    }

    private static void EnsureBookingAccess(Bookings? booking, Guid requesterId)
    {
        if (booking == null)
            throw new InvalidOperationException("The payment's booking could not be determined.");
        if (booking.UserId != requesterId && booking.Field?.SportCenter?.OwnerId != requesterId)
            throw new InvalidOperationException("The requester is not allowed to view this payment.");
    }

    private static PaymentCallbackResultDto CallbackResult(
        PaymentCallbackOutcome outcome,
        Guid? paymentId,
        PaymentStatus? status,
        string? responseCode,
        string message)
    {
        return new PaymentCallbackResultDto
        {
            Outcome = outcome,
            PaymentId = paymentId,
            Status = status,
            GatewayResponseCode = responseCode,
            Message = message
        };
    }

    private static DateTime TruncateToWholeSeconds(DateTime value)
    {
        var utc = AsUtc(value);
        return new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
    }

    private static DateTime AsUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    private static void ValidateId(Guid id, string parameterName)
    {
        ServiceExecutionHelpers.ValidateId(id, parameterName);
    }

    private sealed record CallbackDecision(
        PaymentCallbackResultDto Result,
        bool ApplySuccess,
        bool NotifyFailure,
        bool RetryConfirmation = false);
}
