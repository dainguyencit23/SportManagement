using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportManagement.Data;
using SportManagement.DTOs.Notifications.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Payments.Gateway;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.Refunds.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
using static SportManagement.Services.Implements.RecoveryRules;

namespace SportManagement.Services.Implements;

/// <summary>Implements owner-reviewed refund requests and gateway processing.</summary>
public sealed class RefundService : IRefundService
{
    // TEAM-DECISION: D25 proposes an InitiatorType column to replace this prefix.
    private const string ReasonMetadataPrefix = "[RefundMeta:";
    private readonly AppDbContext _context;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPaymentGateway _paymentGateway;
    private readonly INotificationService _notificationService;
    private readonly ILogger<RefundService> _logger;
    private readonly RefundPolicyOptions _options;

    /// <summary>Initializes the refund service with database, gateway, notification, and policy dependencies.</summary>
    /// <param name="context">The application database context.</param>
    /// <param name="paymentGateway">The payment gateway adapter.</param>
    /// <param name="notificationService">The notification service.</param>
    /// <param name="options">The configured refund policy.</param>
    /// <param name="logger">The service logger.</param>
    public RefundService(
        AppDbContext context,
        IUnitOfWork unitOfWork,
        IPaymentGateway paymentGateway,
        INotificationService notificationService,
        IOptions<RefundPolicyOptions> options,
        ILogger<RefundService> logger)
    {
        _context = context;
        _unitOfWork = unitOfWork;
        _paymentGateway = paymentGateway;
        _notificationService = notificationService;
        _logger = logger;
        _options = options?.Value ?? throw new InvalidOperationException("RefundPolicy configuration is required.");
        ValidateOptions(_options);
    }

    /// <inheritdoc />
    public async Task<RefundDetailDto> CreateAsync(Guid? playerId, CreateRefundRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateId(request.BookingId, nameof(request.BookingId));
        if (!Enum.IsDefined(request.InitiatorType))
            throw new ArgumentException("The refund initiator type is invalid.", nameof(request));
        if (request.Reason?.Length > 450)
            throw new ArgumentException("The refund reason cannot exceed 450 characters.", nameof(request));

        if (request.InitiatorType == RefundInitiatorType.PlayerCancellation)
        {
            if (!playerId.HasValue || playerId.Value == Guid.Empty)
                throw new ArgumentException("A player ID is required for a player cancellation.", nameof(playerId));

            var playerRefund = await CreatePlayerCancellationRefundRowsAsync(
                playerId.Value, request.BookingId, request.Reason);
            await NotifySafelyAsync(
                () => _notificationService.CreateAsync(new CreateNotificationDto
                {
                    UserId = playerRefund.OwnerId,
                    Title = "New refund request",
                    Message = "A player has requested a refund for a booking at your sport center.",
                    Type = NotificationTypes.General,
                    BookingId = request.BookingId
                }),
                "new refund request",
                playerRefund.RefundIds[0]);
            return await GetRefundDetailOrThrowAsync(playerRefund.RefundIds[0]);
        }

        if (playerId.HasValue)
            throw new ArgumentException("System-initiated refunds must not specify a player ID.", nameof(playerId));

        var refundIds = await CreateSystemRefundRowsAsync(
            request.BookingId,
            null,
            request.InitiatorType,
            request.Reason,
            $"system-refund:{request.BookingId:N}:{(int)request.InitiatorType}");
        foreach (var refundId in refundIds)
            await ProcessApprovedRefundAsync(refundId);
        return await GetRefundDetailOrThrowAsync(refundIds[0]);
    }

    /// <inheritdoc />
    public async Task<bool> CreateRecoveryRefundAsync(
        Guid bookingId,
        decimal amount,
        string reason,
        string idempotencyKey)
    {
        ValidateId(bookingId, nameof(bookingId));
        if (amount <= 0m || decimal.Truncate(amount) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount), "Recovery refunds must be a positive whole amount of VND.");
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 150)
            throw new ArgumentException("A recovery refund idempotency key of at most 150 characters is required.", nameof(idempotencyKey));
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A refund reason is required.", nameof(reason));
        if (reason.Length > 450)
            throw new ArgumentException("The refund reason cannot exceed 450 characters.", nameof(reason));

        return await CreateAndProcessRecoveryRefundAsync(
            bookingId, amount, reason, idempotencyKey);
    }

    /// <inheritdoc />
    public async Task<bool> CreateRecoveryPaymentRefundAsync(
        Guid paymentId,
        decimal amount,
        string reason,
        string idempotencyKey)
    {
        ValidateId(paymentId, nameof(paymentId));
        if (amount <= 0m || decimal.Truncate(amount) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount), "Recovery refunds must be a positive whole amount of VND.");
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 150)
            throw new ArgumentException("A recovery refund idempotency key of at most 150 characters is required.", nameof(idempotencyKey));
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A refund reason is required.", nameof(reason));
        if (reason.Length > 450)
            throw new ArgumentException("The refund reason cannot exceed 450 characters.", nameof(reason));

        var payment = await _context.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == paymentId)
            ?? throw new KeyNotFoundException("Payment not found.");
        if (!payment.RecoveryOptionId.HasValue || payment.Status != PaymentStatus.Succeeded)
            throw new InvalidOperationException("Only a successful recovery payment can be refunded by this operation.");

        var alreadyRefundedOutsideOperation = await _context.Refunds
            .AsNoTracking()
            .Where(item => item.PaymentId == paymentId
                && item.Status != RefundStatus.Rejected
                && (item.IdempotencyKey == null
                    || !item.IdempotencyKey.StartsWith(idempotencyKey + ":")))
            .SumAsync(item => (decimal?)item.Amount) ?? 0m;
        var targetAmount = Math.Min(amount, Math.Max(0m, payment.Amount - alreadyRefundedOutsideOperation));
        if (targetAmount <= 0m)
            return true;

        return await CreateAndProcessRecoveryRefundAsync(
            payment.BookingId, targetAmount, reason, idempotencyKey, paymentId);
    }

    private async Task<bool> CreateAndProcessRecoveryRefundAsync(
        Guid bookingId,
        decimal amount,
        string reason,
        string idempotencyKey,
        Guid? paymentId = null)
    {
        var refundIds = await CreateSystemRefundRowsAsync(
            bookingId, amount, RefundInitiatorType.Recovery, reason, idempotencyKey, paymentId);
        foreach (var refundId in refundIds)
        {
            var refund = await LoadRefundForActionAsync(refundId)
                ?? throw new KeyNotFoundException("Refund not found.");
            if (refund.Status == RefundStatus.Approved)
                await ProcessApprovedRefundAsync(refundId);
        }

        var statuses = await _context.Refunds
            .AsNoTracking()
            .Where(item => refundIds.Contains(item.Id))
            .Select(item => item.Status)
            .ToListAsync();
        return statuses.Count == refundIds.Count && statuses.All(status => status == RefundStatus.Succeeded);
    }

    /// <inheritdoc />
    public async Task<int> RetryRecoveryRefundsAsync(int maxCount)
    {
        if (maxCount < 1 || maxCount > 500)
            throw new ArgumentOutOfRangeException(nameof(maxCount),"The retry count must be between 1 and 500.");

        var ids = await _context.Refunds
            .AsNoTracking()
            .Where(item =>
                (item.Status == RefundStatus.Approved
                    || item.Status == RefundStatus.Failed)
                && item.IdempotencyKey != null
                && item.Reason != null
                && item.Reason.StartsWith(
                    $"{ReasonMetadataPrefix}{(int)RefundInitiatorType.Recovery}:"))
            .OrderBy(item => item.CreatedAt)
            .Select(item => item.Id)
            .Take(maxCount)
            .ToListAsync();

        var retried = 0;

        foreach (var id in ids)
        {
            try
            {
                var status = await _context.Refunds
                    .AsNoTracking()
                    .Where(item => item.Id == id)
                    .Select(item => item.Status)
                    .FirstOrDefaultAsync();

                if (status == RefundStatus.Approved)
                {
                    await ProcessApprovedRefundAsync(id);
                }
                else if (status == RefundStatus.Failed)
                {
                    await RetryFailedRefundCoreAsync(id, ownerId: null);
                }

                var finalStatus = await _context.Refunds
                    .AsNoTracking()
                    .Where(item => item.Id == id)
                    .Select(item => (RefundStatus?)item.Status)
                    .FirstOrDefaultAsync();

                if (finalStatus == RefundStatus.Succeeded)
                    retried++;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception,"Recovery refund retry failed for refund {RefundId}.",id);
            }
        }

        return retried;
    }


    public Task<bool> HasRecoveryRefundAsync(string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 150)
            throw new ArgumentException("A recovery refund idempotency key of at most 150 characters is required.", nameof(idempotencyKey));

        return _context.Refunds
            .AsNoTracking()
            .AnyAsync(item => item.IdempotencyKey == idempotencyKey
                || item.IdempotencyKey != null
                    && item.IdempotencyKey.StartsWith(idempotencyKey + ":"));
    }

    private async Task<List<Guid>> CreateSystemRefundRowsAsync(
        Guid bookingId,
        decimal? requestedAmount,
        RefundInitiatorType initiatorType,
        string? reason,
        string idempotencyKey,
        Guid? onlyPaymentId = null)
    {
        return await ExecuteSerializableTransactionAsync(async () =>
        {
            var bookingExists = await _context.Bookings.AnyAsync(item => item.Id == bookingId);
            if (!bookingExists)
                throw new KeyNotFoundException("Booking not found.");

            var existing = await _context.Refunds
                .Where(item => item.IdempotencyKey != null
                    && (item.IdempotencyKey == idempotencyKey
                        || item.IdempotencyKey.StartsWith(idempotencyKey + ":")))
                .OrderBy(item => item.CreatedAt)
                .ToListAsync();
            if (requestedAmount == null && existing.Count > 0)
                return existing.Select(item => item.Id).ToList();

            var payments = await _context.Payments
                .Where(item => item.BookingId == bookingId
                    && item.Status == PaymentStatus.Succeeded
                    && (!onlyPaymentId.HasValue || item.Id == onlyPaymentId.Value))
                .OrderBy(item => item.CreatedAt)
                .ToListAsync();
            if (payments.Count == 0)
                throw new InvalidOperationException("The booking has no successful payment to refund.");

            var paymentIds = payments.Select(item => item.Id).ToList();
            var priorRefunds = await _context.Refunds
                .Where(item => paymentIds.Contains(item.PaymentId) && item.Status != RefundStatus.Rejected)
                .ToListAsync();
            var alreadyAllocated = existing.Sum(item => item.Amount);
            var netPaid = payments.Sum(item => item.Amount) - priorRefunds.Sum(item => item.Amount);
            var amount = requestedAmount ?? netPaid;
            var outstanding = amount - alreadyAllocated;
            if (outstanding <= 0m)
                return existing.Select(item => item.Id).ToList();
            if (outstanding > netPaid)
                throw new InvalidOperationException("The requested recovery refund exceeds the booking's remaining net paid amount.");
            if (decimal.Truncate(outstanding) != outstanding)
                throw new InvalidOperationException("System refunds must be a whole amount of VND.");

            var resultIds = existing.Select(item => item.Id).ToList();
            var now = DateTime.UtcNow;
            foreach (var payment in payments)
            {
                var existingForPayment = existing.FirstOrDefault(item =>
                    string.Equals(item.IdempotencyKey, $"{idempotencyKey}:{payment.Id:N}", StringComparison.Ordinal));
                if (existingForPayment != null)
                    continue;

                var allocated = priorRefunds
                    .Where(item => item.PaymentId == payment.Id)
                    .Sum(item => item.Amount);
                var available = payment.Amount - allocated;
                if (available <= 0m)
                    continue;

                var refundAmount = Math.Min(available, outstanding);
                ValidateRefundablePayment(payment);
                var refund = new Refund
                {
                    PaymentId = payment.Id,
                    Amount = refundAmount,
                    IdempotencyKey = $"{idempotencyKey}:{payment.Id:N}",
                    Reason = EncodeReason(initiatorType, refundAmount >= payment.Amount, reason),
                    Status = RefundStatus.Approved,
                    ReviewedAt = now,
                    CreatedAt = now
                };
                await _context.Refunds.AddAsync(refund);
                resultIds.Add(refund.Id);
                outstanding -= refundAmount;
                if (outstanding <= 0m)
                    break;
            }

            if (outstanding > 0m)
                throw new InvalidOperationException("The booking does not have enough refundable net paid amount.");

            await _context.SaveChangesAsync();
            return resultIds;
        });
    }

    private async Task<(List<Guid> RefundIds, Guid OwnerId)> CreatePlayerCancellationRefundRowsAsync(
        Guid playerId,
        Guid bookingId,
        string? reason)
    {
        return await ExecuteSerializableTransactionAsync(async () =>
        {
            var booking = await _context.Bookings
                .Include(item => item.Field)
                    .ThenInclude(field => field!.SportCenter)
                .Include(item => item.BookingSlots)
                    .ThenInclude(slot => slot.Slot)
                .FirstOrDefaultAsync(item => item.Id == bookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            if (booking.UserId != playerId)
                throw new InvalidOperationException("Only the booking's player can request a cancellation refund.");

            var successfulPayments = await _context.Payments
                .Where(item => item.BookingId == bookingId && item.Status == PaymentStatus.Succeeded)
                .OrderBy(item => item.CreatedAt)
                .ToListAsync();
            if (successfulPayments.Count == 0)
                throw new InvalidOperationException("The booking has no successful payment to refund.");
            EnsureAtMostOneSuccessfulPayment(
                successfulPayments.Count(item => item.RecoveryOptionId == null),
                bookingId);
            foreach (var payment in successfulPayments)
                ValidateRefundablePayment(payment);

            var existingReasons = await _context.Refunds
                .AsNoTracking()
                .Where(item => item.Status != RefundStatus.Rejected
                    && item.Payment != null
                    && item.Payment.BookingId == bookingId)
                .Select(item => item.Reason)
                .ToListAsync();
            if (existingReasons.Any(storedReason =>
                    GetInitiatorType(storedReason) == RefundInitiatorType.PlayerCancellation))
            {
                throw new InvalidOperationException("A cancellation refund already exists for this booking.");
            }

            var netPaid = await CalculateNetPaidAsync(bookingId);
            var totalPaid = successfulPayments.Sum(item => item.Amount);
            var calculation = CalculatePlayerCancellationRefund(booking, DateTime.UtcNow.AddHours(7), totalPaid);
            var requested = decimal.Floor(Math.Min(calculation.RequestedAmount, netPaid));
            if (requested <= 0m)
                throw new InvalidOperationException("The calculated refund amount is zero after rounding down to whole VND.");

            var paymentIds = successfulPayments.Select(item => item.Id).ToList();
            var existingRefunds = await _context.Refunds
                .Where(item => paymentIds.Contains(item.PaymentId) && item.Status != RefundStatus.Rejected)
                .ToListAsync();
            var remaining = requested;
            var refundIds = new List<Guid>();
            var now = DateTime.UtcNow;

            foreach (var payment in successfulPayments)
            {
                var alreadyRefunded = existingRefunds
                    .Where(item => item.PaymentId == payment.Id)
                    .Sum(item => item.Amount);
                var available = payment.Amount - alreadyRefunded;
                if (available <= 0m)
                    continue;

                var amount = Math.Min(available, remaining);
                var refund = new Refund
                {
                    PaymentId = payment.Id,
                    Amount = amount,
                    Reason = EncodeReason(
                        RefundInitiatorType.PlayerCancellation,
                        amount >= payment.Amount,
                        reason),
                    Status = RefundStatus.Pending,
                    CreatedAt = now
                };
                await _context.Refunds.AddAsync(refund);
                refundIds.Add(refund.Id);
                remaining -= amount;
                if (remaining <= 0m)
                    break;
            }

            if (remaining > 0m)
                throw new InvalidOperationException("The booking does not have enough refundable net paid amount.");

            await _context.SaveChangesAsync();
            return (refundIds, booking.Field?.SportCenter?.OwnerId
                ?? throw new InvalidOperationException("The booking's sport center owner could not be determined."));
        });
    }

    /// <inheritdoc />
    public async Task<RefundDetailDto> ApproveAsync(ApproveRefundDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateId(request.RefundId, nameof(request.RefundId));
        ValidateId(request.OwnerId, nameof(request.OwnerId));

        await ExecuteSerializableTransactionAsync(async () =>
        {
            var refund = await LoadRefundForActionAsync(request.RefundId)
                ?? throw new KeyNotFoundException("Refund not found.");
            EnsureOwner(refund, request.OwnerId);
            if (refund.Status != RefundStatus.Pending)
                throw new InvalidOperationException("Only Pending refunds can be approved.");

            var now = DateTime.UtcNow;
            var updated = await _context.Refunds
                .Where(item => item.Id == request.RefundId && item.Status == RefundStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.Status, RefundStatus.Approved)
                    .SetProperty(item => item.ReviewedBy, (Guid?)request.OwnerId)
                    .SetProperty(item => item.ReviewedAt, (DateTime?)now));
            if (updated != 1)
                throw new InvalidOperationException("The refund is no longer Pending.");
        });

        await ProcessApprovedRefundAsync(request.RefundId);
        return await GetRefundDetailOrThrowAsync(request.RefundId);
    }

    /// <inheritdoc />
    public async Task<RefundDetailDto> RejectAsync(RejectRefundDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateId(request.RefundId, nameof(request.RefundId));
        ValidateId(request.OwnerId, nameof(request.OwnerId));
        if (string.IsNullOrWhiteSpace(request.RejectReason))
            throw new ArgumentException("A rejection reason is required.", nameof(request));
        if (request.RejectReason.Length > 500)
            throw new ArgumentException("The rejection reason cannot exceed 500 characters.", nameof(request));

        var playerId = await ExecuteSerializableTransactionAsync(async () =>
        {
            var refund = await LoadRefundForActionAsync(request.RefundId)
                ?? throw new KeyNotFoundException("Refund not found.");
            EnsureOwner(refund, request.OwnerId);
            if (refund.Status != RefundStatus.Pending)
                throw new InvalidOperationException("Only Pending refunds can be rejected.");

            var now = DateTime.UtcNow;
            var updated = await _context.Refunds
                .Where(item => item.Id == request.RefundId && item.Status == RefundStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.Status, RefundStatus.Rejected)
                    .SetProperty(item => item.RejectReason, request.RejectReason.Trim())
                    .SetProperty(item => item.ReviewedBy, (Guid?)request.OwnerId)
                    .SetProperty(item => item.ReviewedAt, (DateTime?)now));
            if (updated != 1)
                throw new InvalidOperationException("The refund is no longer Pending.");

            return refund.Payment?.Booking?.UserId
                ?? throw new InvalidOperationException("The refund's booking player could not be determined.");
        });
        var bookingId = await GetBookingIdAsync(request.RefundId);

        await NotifySafelyAsync(
            () => _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = playerId,
                Title = "Refund request rejected",
                Message = $"Your refund request was rejected: {request.RejectReason.Trim()}",
                Type = NotificationTypes.General,
                BookingId = bookingId
            }),
            "refund rejection",
            request.RefundId);

        return await GetRefundDetailOrThrowAsync(request.RefundId);
    }

    private Task ExecuteSerializableTransactionAsync(Func<Task> operation) =>
        ServiceExecutionHelpers.ExecuteSerializableTransactionAsync(
            _unitOfWork, operation, "refund");

    /// <inheritdoc />
    public async Task<RefundDetailDto> RetryFailedAsync(Guid refundId, Guid ownerId)
    {
        // TEAM-DECISION: D25 (proposed, needs team confirmation): retry reuses the same RefundId as gateway idempotency key; a definitive gateway failure is replayed, a per-attempt key needs a new column.
        ValidateId(refundId, nameof(refundId));
        ValidateId(ownerId, nameof(ownerId));

        await RetryFailedRefundCoreAsync(refundId, ownerId);

        return await GetRefundDetailOrThrowAsync(refundId);
    }

    private async Task RetryFailedRefundCoreAsync(Guid refundId, Guid? ownerId)
    {
        var refund = await LoadRefundWithPaymentAsync(refundId)
            ?? throw new KeyNotFoundException("Refund not found.");
        if (ownerId.HasValue)
            EnsureOwner(refund, ownerId.Value);
        else if (GetInitiatorType(refund.Reason) != RefundInitiatorType.Recovery)
            throw new UnauthorizedAccessException("System retries are limited to recovery refunds.");

        if (refund.Status != RefundStatus.Failed)
            throw new InvalidOperationException("Only Failed refunds can be retried.");

        var gatewayRequest = BuildGatewayRequest(refund);
        var gatewayStatus = await _paymentGateway.QueryRefundAsync(new GatewayRefundQueryRequest
        {
            RefundId = refund.Id,
            MerchantReference = gatewayRequest.MerchantReference,
            TransactionDateUtc = gatewayRequest.TransactionDateUtc
        });

        if (gatewayStatus.Status == GatewayRefundStatus.Succeeded)
        {
            await ApplyDefinitiveGatewayResultAsync(
                refundId, gatewayStatus, RefundStatus.Failed, allowProcessing: true);
            return;
        }

        if (gatewayStatus.Status == GatewayRefundStatus.Pending)
        {
            await ExecuteSerializableTransactionAsync(async () =>
            {
                await EnsureRetryStillAllowedAsync(refundId, ownerId);
                var updated = await _context.Refunds
                    .Where(item => item.Id == refundId && item.Status == RefundStatus.Failed)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.Status, RefundStatus.Processing)
                        .SetProperty(item => item.GatewayResponseCode, gatewayStatus.ResponseCode));
                if (updated != 1)
                    throw new InvalidOperationException("The refund is no longer Failed.");
            });
            return;
        }

        var mayRetry = await ExecuteSerializableTransactionAsync(async () =>
        {
            await EnsureRetryStillAllowedAsync(refundId, ownerId);
            var updated = await _context.Refunds
                .Where(item => item.Id == refundId && item.Status == RefundStatus.Failed)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, RefundStatus.Processing));
            return updated == 1;
        });

        // The player was already told about the first failure, so a retry that fails again stays silent.
        if (mayRetry)
            await CallGatewayAndApplyResultAsync(refundId, gatewayRequest, notifyFailure: false);
    }

    private async Task EnsureRetryStillAllowedAsync(Guid refundId, Guid? ownerId)
    {
        var current = await LoadRefundForActionAsync(refundId)
            ?? throw new KeyNotFoundException("Refund not found.");
        if (ownerId.HasValue)
            EnsureOwner(current, ownerId.Value);
        else if (GetInitiatorType(current.Reason) != RefundInitiatorType.Recovery)
            throw new UnauthorizedAccessException("System retries are limited to recovery refunds.");

        if (current.Status != RefundStatus.Failed)
            throw new InvalidOperationException("The refund is no longer Failed.");
    }

    /// <inheritdoc />
    public async Task<int> ReconcileProcessingAsync()
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-_options.ProcessingReconciliationAgeMinutes);
        // ASSUMPTION: D22 uses ReviewedAt as the Processing age, falling back to CreatedAt because no Processing timestamp exists.
        var refundIds = await _context.Refunds
            .AsNoTracking()
            .Where(item => item.Status == RefundStatus.Processing && (item.ReviewedAt ?? item.CreatedAt) <= cutoff)
            .OrderBy(item => item.CreatedAt)
            .Select(item => item.Id)
            .ToListAsync();

        var updatedCount = 0;
        foreach (var refundId in refundIds)
        {
            var refund = await LoadRefundWithPaymentAsync(refundId);
            if (refund is null)
                continue;

            var gatewayRequest = BuildGatewayRequest(refund);
            GatewayRefundResult result;
            try
            {
                // RULE: This catch is outside any database transaction; a query failure only skips this refund.
                result = await _paymentGateway.QueryRefundAsync(new GatewayRefundQueryRequest
                {
                    RefundId = refund.Id,
                    MerchantReference = gatewayRequest.MerchantReference,
                    TransactionDateUtc = gatewayRequest.TransactionDateUtc
                });
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Gateway refund query failed for refund {RefundId}; skipping reconciliation.", refundId);
                continue;
            }

            if (result.Status is not (GatewayRefundStatus.Succeeded or GatewayRefundStatus.Failed))
                continue;

            if (await ApplyDefinitiveGatewayResultAsync(refundId, result, RefundStatus.Processing, allowProcessing: false))
                updatedCount++;
        }

        return updatedCount;
    }

    /// <inheritdoc />
    public async Task<PagedResultDto<PendingRefundRequestDto>> GetPendingByOwnerAsync(
        Guid ownerId,
        PaginationParams pagination)
    {
        ValidateId(ownerId, nameof(ownerId));
        ArgumentNullException.ThrowIfNull(pagination);

        var query = _context.Refunds
            .AsNoTracking()
            .Where(item => item.Status == RefundStatus.Pending
                && item.Payment != null
                && item.Payment.Booking != null
                && item.Payment.Booking.Field != null
                && item.Payment.Booking.Field.SportCenter != null
                && item.Payment.Booking.Field.SportCenter.OwnerId == ownerId);

        var totalCount = await query.CountAsync();
        var refunds = await query
            .OrderByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Skip((pagination.PageNumber - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Include(item => item.Payment)
                .ThenInclude(payment => payment!.Booking)
                    .ThenInclude(booking => booking!.User)
            .ToListAsync();

        var items = refunds.Select(refund => new PendingRefundRequestDto
        {
            RefundId = refund.Id,
            BookingId = refund.Payment?.BookingId ?? Guid.Empty,
            PaymentId = refund.PaymentId,
            Amount = refund.Amount,
            Reason = GetDisplayReason(refund.Reason),
            CreatedAt = refund.CreatedAt,
            PlayerName = refund.Payment?.Booking?.User?.Name,
            BookingDate = refund.Payment?.Booking?.BookingDate
        }).ToList();

        return new PagedResultDto<PendingRefundRequestDto>(items, totalCount, pagination.PageNumber, pagination.PageSize);
    }

    /// <inheritdoc />
    public Task<PagedResultDto<PendingRefundRequestDto>> GetFailedByOwnerAsync(
        Guid ownerId,
        PaginationParams pagination)
        => GetOwnerRefundsByStatusAsync(ownerId, pagination, RefundStatus.Failed);

    /// <inheritdoc />
    public Task<PagedResultDto<PendingRefundRequestDto>> GetResolvedByOwnerAsync(
        Guid ownerId,
        PaginationParams pagination)
        => GetOwnerRefundsByStatusAsync(ownerId, pagination, RefundStatus.Succeeded, RefundStatus.Rejected);

    private async Task<PagedResultDto<PendingRefundRequestDto>> GetOwnerRefundsByStatusAsync(
        Guid ownerId,
        PaginationParams pagination,
        params RefundStatus[] statuses)
    {
        ValidateId(ownerId, nameof(ownerId));
        ArgumentNullException.ThrowIfNull(pagination);

        var query = _context.Refunds
            .AsNoTracking()
            .Where(item => statuses.Contains(item.Status)
                && item.Payment != null
                && item.Payment.Booking != null
                && item.Payment.Booking.Field != null
                && item.Payment.Booking.Field.SportCenter != null
                && item.Payment.Booking.Field.SportCenter.OwnerId == ownerId);

        var totalCount = await query.CountAsync();
        var refunds = await query
            .OrderByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Skip((pagination.PageNumber - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Include(item => item.Payment)
                .ThenInclude(payment => payment!.Booking)
                    .ThenInclude(booking => booking!.User)
            .ToListAsync();

        var items = refunds.Select(refund => new PendingRefundRequestDto
        {
            RefundId = refund.Id,
            BookingId = refund.Payment?.BookingId ?? Guid.Empty,
            PaymentId = refund.PaymentId,
            Amount = refund.Amount,
            Reason = GetDisplayReason(refund.Reason),
            CreatedAt = refund.CreatedAt,
            PlayerName = refund.Payment?.Booking?.User?.Name,
            BookingDate = refund.Payment?.Booking?.BookingDate,
            Status = refund.Status,
            GatewayResponseCode = refund.GatewayResponseCode
        }).ToList();

        return new PagedResultDto<PendingRefundRequestDto>(items, totalCount, pagination.PageNumber, pagination.PageSize);
    }

    /// <inheritdoc />
    public async Task<decimal> GetNetPaidAsync(Guid bookingId)
    {
        ValidateId(bookingId, nameof(bookingId));
        return await CalculateNetPaidAsync(bookingId);
    }

    /// <inheritdoc />
    public async Task<CancellationRefundQuoteDto> GetCancellationRefundQuoteAsync(Guid bookingId)
    {
        ValidateId(bookingId, nameof(bookingId));

        var booking = await _context.Bookings
            .AsNoTracking()
            .Include(item => item.BookingSlots)
                .ThenInclude(slot => slot.Slot)
            .FirstOrDefaultAsync(item => item.Id == bookingId)
            ?? throw new KeyNotFoundException("Booking not found.");
        var successfulPayments = await _context.Payments
            .AsNoTracking()
            .Where(payment => payment.BookingId == bookingId
                && payment.Status == PaymentStatus.Succeeded
                && payment.RecoveryOptionId == null)
            .OrderBy(payment => payment.CreatedAt)
            .ToListAsync();

        var netPaid = await CalculateNetPaidAsync(bookingId);
        var localNow = DateTime.UtcNow.AddHours(7);
        var totalPaid = await _context.Payments
            .Where(payment => payment.BookingId == bookingId && payment.Status == PaymentStatus.Succeeded)
            .SumAsync(payment => (decimal?)payment.Amount) ?? 0m;
        var percentage = GetPlayerCancellationRefundPercentage(booking, localNow);
        EnsureAtMostOneSuccessfulPayment(successfulPayments.Count, bookingId);
        var payment = successfulPayments.FirstOrDefault();
        if (payment is null)
        {
            return new CancellationRefundQuoteDto
            {
                BookingId = bookingId,
                NetPaid = netPaid,
                RefundPercentage = percentage,
                IsSupported = true,
                Message = "The booking has no successful payment to refund."
            };
        }

        try
        {
            ValidateRefundablePayment(payment);
        }
        catch (InvalidOperationException exception)
        {
            return new CancellationRefundQuoteDto
            {
                BookingId = bookingId,
                PaymentId = payment.Id,
                NetPaid = netPaid,
                RefundPercentage = percentage,
                IsSupported = false,
                Message = exception.Message
            };
        }

        var calculation = CalculatePlayerCancellationRefund(booking, localNow, totalPaid);
        var refundAmount = netPaid <= 0m
            ? 0m
            : decimal.Floor(Math.Min(calculation.RequestedAmount, netPaid));
        percentage = calculation.Percentage;
        return new CancellationRefundQuoteDto
        {
            BookingId = bookingId,
            PaymentId = payment.Id,
            NetPaid = netPaid,
            RefundPercentage = percentage,
            RefundAmount = Math.Max(0m, refundAmount),
            IsSupported = true,
            Message = netPaid <= 0m
                ? "The booking has no remaining net paid amount to refund."
                : refundAmount <= 0m
                    ? "The cancellation policy calculates a zero refund amount."
                    : null
        };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RefundDetailDto>> GetByBookingIdAsync(Guid bookingId, Guid requesterId)
    {
        ValidateId(bookingId, nameof(bookingId));
        ValidateId(requesterId, nameof(requesterId));

        var booking = await _context.Bookings
            .AsNoTracking()
            .Include(item => item.Field)
                .ThenInclude(field => field!.SportCenter)
            .FirstOrDefaultAsync(item => item.Id == bookingId)
            ?? throw new KeyNotFoundException("Booking not found.");
        if (booking.UserId != requesterId && booking.Field?.SportCenter?.OwnerId != requesterId)
            throw new InvalidOperationException("The requester is not allowed to view this booking.");

        var refunds = await _context.Refunds
            .AsNoTracking()
            .Where(item => item.Payment != null && item.Payment.BookingId == bookingId)
            .Include(item => item.Payment)
            .OrderByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .ToListAsync();
        return refunds.Select(MapToDetail).ToList();
    }

    /// <inheritdoc />
    public async Task<PagedResultDto<RefundDetailDto>> GetByUserIdAsync(Guid userId, PaginationParams pagination)
    {
        ValidateId(userId, nameof(userId));
        ArgumentNullException.ThrowIfNull(pagination);

        var query = _context.Refunds
            .AsNoTracking()
            .Where(item => item.Payment != null
                && item.Payment.Booking != null
                && item.Payment.Booking.UserId == userId);
        var totalCount = await query.CountAsync();
        var refunds = await query
            .OrderByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Skip((pagination.PageNumber - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Include(item => item.Payment)
            .ToListAsync();
        var items = refunds.Select(MapToDetail).ToList();
        return new PagedResultDto<RefundDetailDto>(items, totalCount, pagination.PageNumber, pagination.PageSize);
    }

    private async Task ProcessApprovedRefundAsync(Guid refundId)
    {
        var refund = await LoadRefundWithPaymentAsync(refundId)
            ?? throw new KeyNotFoundException("Refund not found.");
        var gatewayRequest = BuildGatewayRequest(refund);

        var shouldProcess = await ExecuteSerializableTransactionAsync(async () =>
        {
            var current = await _context.Refunds.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == refundId)
                ?? throw new KeyNotFoundException("Refund not found.");
            if (current.Status != RefundStatus.Approved)
                return false;

            var updated = await _context.Refunds
                .Where(item => item.Id == refundId && item.Status == RefundStatus.Approved)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, RefundStatus.Processing));
            return updated == 1;
        });

        if (shouldProcess)
            await CallGatewayAndApplyResultAsync(refundId, gatewayRequest);
    }

    private async Task CallGatewayAndApplyResultAsync(Guid refundId, GatewayRefundRequest request, bool notifyFailure = true)
    {
        GatewayRefundResult result;
        try
        {
            // RULE: This catch is outside any database transaction; gateway failure leaves the committed refund Processing.
            result = await _paymentGateway.RefundAsync(request);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Gateway refund call failed for refund {RefundId}; leaving it Processing.", refundId);
            return;
        }

        if (result.Status is GatewayRefundStatus.Succeeded or GatewayRefundStatus.Failed)
            await ApplyDefinitiveGatewayResultAsync(refundId, result, RefundStatus.Processing, allowProcessing: false, notifyFailure);
    }

    private async Task<bool> ApplyDefinitiveGatewayResultAsync(
        Guid refundId,
        GatewayRefundResult result,
        RefundStatus expectedStatus,
        bool allowProcessing,
        bool notifyFailure = true)
    {
        var finalStatus = result.Status switch
        {
            GatewayRefundStatus.Succeeded => RefundStatus.Succeeded,
            GatewayRefundStatus.Failed => RefundStatus.Failed,
            _ => throw new ArgumentOutOfRangeException(nameof(result), "Only definitive gateway results can be applied.")
        };

        var updated = await ExecuteSerializableTransactionAsync(async () =>
        {
            var allowedStatuses = allowProcessing
                ? new[] { expectedStatus, RefundStatus.Processing }
                : new[] { expectedStatus };
            return await _context.Refunds
                .Where(item => item.Id == refundId && allowedStatuses.Contains(item.Status))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.Status, finalStatus)
                    .SetProperty(item => item.GatewayResponseCode, result.ResponseCode)
                    .SetProperty(item => item.GatewayTransactionNo,
                        string.IsNullOrWhiteSpace(result.GatewayTransactionNo) ? null : result.GatewayTransactionNo)
                    .SetProperty(item => item.RefundedAt,
                        finalStatus == RefundStatus.Succeeded ? result.ProcessedAtUtc ?? DateTime.UtcNow : null));
        });

        if (updated == 0)
            return false;

        if (finalStatus == RefundStatus.Succeeded)
        {
            await NotifySafelyAsync(
                () => _notificationService.NotifyRefundCompletedAsync(refundId),
                "refund completed",
                refundId);
        }
        else if (notifyFailure)
        {
            await NotifySafelyAsync(
                () => _notificationService.NotifyRefundFailedAsync(refundId),
                "refund failed",
                refundId);
        }

        return true;
    }

    private async Task<decimal> CalculateNetPaidAsync(Guid bookingId)
    {
        var successfulAmounts = await _context.Payments
            .AsNoTracking()
            .Where(payment => payment.BookingId == bookingId && payment.Status == PaymentStatus.Succeeded)
            .Select(payment => payment.Amount)
            .ToListAsync();

        var paid = successfulAmounts.Sum();
        var refunded = await _context.Refunds
            .AsNoTracking()
            .Where(refund => refund.Payment != null
                && refund.Payment.BookingId == bookingId
                && refund.Status != RefundStatus.Rejected)
            .SumAsync(refund => (decimal?)refund.Amount) ?? 0m;
        return paid - refunded;
    }

    private (decimal Percentage, decimal RequestedAmount) CalculatePlayerCancellationRefund(
        Bookings booking,
        DateTime localNow,
        decimal totalPaid)
    {
        var percentage = GetPlayerCancellationRefundPercentage(booking, localNow);
        var requestedAmount = totalPaid * percentage / 100m;
        return (percentage, requestedAmount);
    }

    private decimal GetPlayerCancellationRefundPercentage(Bookings booking, DateTime localNow)
    {
        var start = GetBookingStart(booking);
        // BookingDate and slot StartTime are interpreted in the configured business time zone.
        var hoursBeforeStart = (decimal)Math.Max(0d, (start - localNow).TotalHours);
        return _options.PlayerCancellationTiers
            .Where(item => item.MinimumHoursBeforeStart <= hoursBeforeStart)
            .OrderByDescending(item => item.MinimumHoursBeforeStart)
            .First()
            .RefundPercentage;
    }

    private async Task<Refund?> LoadRefundForActionAsync(Guid refundId)
    {
        return await _context.Refunds
            .AsNoTracking()
            .Include(item => item.Payment)
                .ThenInclude(payment => payment!.Booking)
                    .ThenInclude(booking => booking!.Field)
                        .ThenInclude(field => field!.SportCenter)
            .Include(item => item.Payment)
                .ThenInclude(payment => payment!.Booking)
                    .ThenInclude(booking => booking!.User)
            .FirstOrDefaultAsync(item => item.Id == refundId);
    }

    private async Task<Refund?> LoadRefundWithPaymentAsync(Guid refundId)
    {
        return await _context.Refunds
            .AsNoTracking()
            .Include(item => item.Payment)
            .FirstOrDefaultAsync(item => item.Id == refundId);
    }

    private async Task<RefundDetailDto> GetRefundDetailOrThrowAsync(Guid refundId)
    {
        var refund = await LoadRefundWithPaymentAsync(refundId)
            ?? throw new KeyNotFoundException("Refund not found.");
        return MapToDetail(refund);
    }

    private async Task<Guid> GetBookingIdAsync(Guid refundId)
    {
        return await _context.Refunds
            .AsNoTracking()
            .Where(item => item.Id == refundId)
            .Select(item => item.Payment == null ? (Guid?)null : item.Payment.BookingId)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("The refund's booking could not be determined.");
    }

    private static GatewayRefundRequest BuildGatewayRequest(Refund refund)
    {
        var payment = refund.Payment
            ?? throw new InvalidOperationException("The refund's payment could not be determined.");
        ValidateRefundablePayment(payment);

        var transactionDateUtc = DateTime.SpecifyKind(payment.CreatedAt!.Value, DateTimeKind.Utc);
        return new GatewayRefundRequest
        {
            RefundId = refund.Id,
            MerchantReference = payment.Id.ToString("N"),
            GatewayTransactionNo = payment.GatewayTransactionNo!,
            TransactionDateUtc = transactionDateUtc,
            Amount = refund.Amount,
            IsFullRefund = GetIsFullRefund(refund.Reason),
            Reason = GetDisplayReason(refund.Reason) ?? "Booking refund",
            RequestedBy = refund.ReviewedBy?.ToString("N") ?? "system"
        };
    }

    private static void ValidateRefundablePayment(Payments payment)
    {
        // TEAM-DECISION: D24 supports VNPay only and rejects incomplete original transaction data before inserting a Refund.
        if (payment.PaymentMethod != PaymentMethod.VNPay)
            throw new InvalidOperationException("Refunds of cash and bank-transfer payments are not supported yet; only VNPay refunds are supported.");
        if (string.IsNullOrWhiteSpace(payment.GatewayTransactionNo) || !payment.CreatedAt.HasValue)
            throw new InvalidOperationException("The VNPay payment is missing its gateway transaction number or creation time and cannot be refunded.");
    }

    private static string EncodeReason(RefundInitiatorType initiatorType, bool isFullRefund, string? reason)
    {
        return $"{ReasonMetadataPrefix}{(int)initiatorType}:{(isFullRefund ? 1 : 0)}]{reason?.Trim()}";
    }

    private static string? GetDisplayReason(string? storedReason)
    {
        if (storedReason is null)
            return null;
        if (!storedReason.StartsWith(ReasonMetadataPrefix, StringComparison.Ordinal))
            return storedReason;

        var metadataEnd = storedReason.IndexOf(']');
        if (metadataEnd < 0)
            return storedReason;
        var reason = storedReason[(metadataEnd + 1)..].Trim();
        return string.IsNullOrWhiteSpace(reason) ? null : reason;
    }

    private static bool GetIsFullRefund(string? storedReason)
    {
        if (storedReason is null || !storedReason.StartsWith(ReasonMetadataPrefix, StringComparison.Ordinal))
            return false;

        var metadataEnd = storedReason.IndexOf(']');
        if (metadataEnd < 0)
            return false;
        var metadata = storedReason[ReasonMetadataPrefix.Length..metadataEnd].Split(':');
        return metadata.Length == 2 && metadata[1] == "1";
    }

    private static RefundInitiatorType? GetInitiatorType(string? storedReason)
    {
        if (storedReason is null || !storedReason.StartsWith(ReasonMetadataPrefix, StringComparison.Ordinal))
            return null;

        var metadataEnd = storedReason.IndexOf(']');
        if (metadataEnd < 0)
            return null;
        var metadata = storedReason[ReasonMetadataPrefix.Length..metadataEnd].Split(':');
        if (metadata.Length != 2
            || !int.TryParse(metadata[0], out var initiatorValue)
            || !Enum.IsDefined(typeof(RefundInitiatorType), initiatorValue))
            return null;

        return (RefundInitiatorType)initiatorValue;
    }

    private static RefundDetailDto MapToDetail(Refund refund)
    {
        return new RefundDetailDto
        {
            RefundId = refund.Id,
            BookingId = refund.Payment?.BookingId ?? Guid.Empty,
            PaymentId = refund.PaymentId,
            Amount = refund.Amount,
            Reason = GetDisplayReason(refund.Reason),
            Status = refund.Status,
            CreatedAt = refund.CreatedAt,
            GatewayTransactionNo = refund.GatewayTransactionNo,
            GatewayResponseCode = refund.GatewayResponseCode,
            ReviewedBy = refund.ReviewedBy,
            ReviewedAt = refund.ReviewedAt,
            RejectReason = refund.RejectReason,
            RefundedAt = refund.RefundedAt
        };
    }

    private static void EnsureOwner(Refund refund, Guid ownerId)
    {
        if (refund.Payment?.Booking?.Field?.SportCenter?.OwnerId != ownerId)
            throw new UnauthorizedAccessException("Only the sport center owner can perform this refund operation.");
    }

    private static void EnsureAtMostOneSuccessfulPayment(int count, Guid bookingId)
    {
        // TEAM-DECISION: D21 treats multiple successful payments for one booking as inconsistent data.
        if (count > 1)
            throw new InvalidOperationException($"Booking {bookingId} has more than one Succeeded payment; this is a data inconsistency.");
    }

    private static void ValidateId(Guid id, string parameterName)
    {
        ServiceExecutionHelpers.ValidateId(id, parameterName, "ID must not be empty.");
    }

    private static void ValidateOptions(RefundPolicyOptions options)
    {
        if (options.ProcessingReconciliationAgeMinutes <= 0)
            throw new InvalidOperationException("RefundPolicy:ProcessingReconciliationAgeMinutes must be greater than zero.");
        if (options.PlayerCancellationTiers is null || options.PlayerCancellationTiers.Count == 0)
            throw new InvalidOperationException("RefundPolicy:PlayerCancellationTiers must contain at least one tier.");
        if (options.PlayerCancellationTiers.Any(tier => tier is null
            || tier.MinimumHoursBeforeStart < 0m
            || tier.RefundPercentage < 0m
            || tier.RefundPercentage > 100m))
            throw new InvalidOperationException("RefundPolicy tiers require nonnegative thresholds and percentages from zero through one hundred.");
        if (options.PlayerCancellationTiers
            .GroupBy(tier => tier.MinimumHoursBeforeStart)
            .Any(group => group.Count() > 1))
            throw new InvalidOperationException("RefundPolicy tier thresholds must be unique.");
        if (!options.PlayerCancellationTiers.Any(tier => tier.MinimumHoursBeforeStart == 0m))
            throw new InvalidOperationException("RefundPolicy:PlayerCancellationTiers must include a zero-hour tier.");
    }

    private Task NotifySafelyAsync(Func<Task> notification, string eventName, Guid refundId) =>
        ServiceExecutionHelpers.TrySendNotificationAsync(
            _logger, notification, eventName, "refund", refundId, LogLevel.Error);

    private Task<T> ExecuteSerializableTransactionAsync<T>(Func<Task<T>> operation) =>
        ServiceExecutionHelpers.ExecuteSerializableTransactionAsync(
            _unitOfWork, operation, "refund");
}