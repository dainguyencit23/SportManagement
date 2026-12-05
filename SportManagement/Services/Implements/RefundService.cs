using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportManagement.Data;
using SportManagement.DTOs.Notifications.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Payments.Gateway;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.Refunds.Responses;
using SportManagement.Models;
using SportManagement.Services.Exceptions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

/// <summary>Implements owner-reviewed refund requests and gateway processing.</summary>
public sealed class RefundService : IRefundService
{
    // TEAM-DECISION: D25 proposes an InitiatorType column to replace this prefix.
    private const string ReasonMetadataPrefix = "[RefundMeta:";
    private readonly AppDbContext _context;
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
        IPaymentGateway paymentGateway,
        INotificationService notificationService,
        IOptions<RefundPolicyOptions> options,
        ILogger<RefundService> logger)
    {
        _context = context;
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

        var creation = await ExecuteSerializableTransactionAsync(async () =>
        {
            var booking = await _context.Bookings
                .Include(item => item.Field)
                    .ThenInclude(field => field!.SportCenter)
                .Include(item => item.BookingSlots)
                    .ThenInclude(slot => slot.Slot)
                .FirstOrDefaultAsync(item => item.Id == request.BookingId)
                ?? throw new KeyNotFoundException("Booking not found.");

            if (request.InitiatorType == RefundInitiatorType.PlayerCancellation)
            {
                if (!playerId.HasValue || playerId.Value == Guid.Empty)
                    throw new ArgumentException("A player ID is required for a player cancellation.", nameof(playerId));
                if (booking.UserId != playerId.Value)
                    throw new InvalidOperationException("Only the booking's player can request a cancellation refund.");
            }
            else
            {
                // RULE: System initiator types are accepted only from trusted internal callers; playerId must be null.
                if (playerId.HasValue)
                    throw new ArgumentException("System-initiated refunds must not specify a player ID.", nameof(playerId));
            }

            var successfulPayments = await _context.Payments
                .Where(payment => payment.BookingId == request.BookingId && payment.Status == PaymentStatus.Succeeded)
                .OrderBy(payment => payment.CreatedAt)
                .ToListAsync();
            EnsureAtMostOneSuccessfulPayment(successfulPayments.Count, request.BookingId);
            if (successfulPayments.Count == 0)
                throw new InvalidOperationException("The booking has no successful payment to refund.");

            var payment = successfulPayments[0];
            ValidateRefundablePayment(payment);

            if (request.InitiatorType == RefundInitiatorType.PlayerCancellation)
            {
                var existingReasons = await _context.Refunds
                    .AsNoTracking()
                    .Where(refund => refund.Status != RefundStatus.Rejected
                        && refund.Payment != null
                        && refund.Payment.BookingId == request.BookingId)
                    .Select(refund => refund.Reason)
                    .ToListAsync();
                if (existingReasons.Any(reason => GetInitiatorType(reason) == RefundInitiatorType.PlayerCancellation))
                    throw new InvalidOperationException("A cancellation refund already exists for this booking");
            }

            // RULE: NetPaid counts every refund except Rejected, including Pending, Approved, Processing, Succeeded, and Failed.
            var netPaid = await CalculateNetPaidAsync(request.BookingId);
            if (netPaid <= 0m)
                throw new InvalidOperationException("The booking has no remaining net paid amount to refund.");

            var requestedAmount = netPaid;
            if (request.InitiatorType == RefundInitiatorType.PlayerCancellation)
            {
                requestedAmount = CalculatePlayerCancellationRefund(payment, booking, DateTime.Now).RequestedAmount;
            }
            else if (request.InitiatorType == RefundInitiatorType.Recovery && request.Amount.HasValue)
            {
                // ADDED: A recovery swap to a cheaper field refunds only the price difference; it is still capped by NetPaid below.
                if (request.Amount.Value <= 0m)
                    throw new ArgumentException("The recovery refund amount must be greater than zero.", nameof(request));
                requestedAmount = request.Amount.Value;
            }

            // TEAM-DECISION: D23 rounds down to whole VND and stores exactly the amount sent to the gateway.
            // TEAM-DECISION: D26 calculates player cancellation percentages from payment.Amount, then caps by NetPaid.
            var amount = decimal.Floor(Math.Min(requestedAmount, netPaid));
            if (amount <= 0m)
                throw new InvalidOperationException("The calculated refund amount is zero after rounding down to whole VND.");
            if (amount > netPaid)
                throw new InvalidOperationException("The calculated refund exceeds the booking's net paid amount.");
            var isFullRefund = amount >= payment.Amount;

            var now = DateTime.UtcNow;
            var refund = new Refund
            {
                PaymentId = payment.Id,
                Amount = amount,
                Reason = EncodeReason(request.InitiatorType, isFullRefund, request.Reason),
                Status = request.InitiatorType == RefundInitiatorType.PlayerCancellation
                    ? RefundStatus.Pending
                    : RefundStatus.Approved,
                ReviewedBy = null,
                ReviewedAt = request.InitiatorType == RefundInitiatorType.PlayerCancellation ? null : now,
                CreatedAt = now
            };

            // RULE: Refunds are separate rows; this service never changes Payments.Status.
            await _context.Refunds.AddAsync(refund);
            await _context.SaveChangesAsync();

            return (refund.Id, booking.Field?.SportCenter?.OwnerId
                ?? throw new InvalidOperationException("The booking's sport center owner could not be determined."), booking.UserId);
        });

        if (request.InitiatorType == RefundInitiatorType.PlayerCancellation)
        {
            await NotifySafelyAsync(
                () => _notificationService.CreateAsync(new CreateNotificationDto
                {
                    UserId = creation.Item2,
                    Title = "New refund request",
                    Message = "A player has requested a refund for a booking at your sport center.",
                    Type = NotificationTypes.General,
                    BookingId = request.BookingId
                }),
                "new refund request",
                creation.Id);
        }
        else
        {
            await ProcessApprovedRefundAsync(creation.Id);
        }

        return await GetRefundDetailOrThrowAsync(creation.Id);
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

    private async Task ExecuteSerializableTransactionAsync(Func<Task> operation)
    {
        await ExecuteSerializableTransactionAsync(async () =>
        {
            await operation();
            return true;
        });
    }

    /// <inheritdoc />
    public async Task<RefundDetailDto> RetryFailedAsync(Guid refundId, Guid ownerId)
    {
        // TEAM-DECISION: D25 (proposed, needs team confirmation): retry reuses the same RefundId as gateway idempotency key; a definitive gateway failure is replayed, a per-attempt key needs a new column.
        ValidateId(refundId, nameof(refundId));
        ValidateId(ownerId, nameof(ownerId));

        var refund = await LoadRefundForActionAsync(refundId)
            ?? throw new KeyNotFoundException("Refund not found.");
        EnsureOwner(refund, ownerId);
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
            await ApplyDefinitiveGatewayResultAsync(refundId, gatewayStatus, RefundStatus.Failed, allowProcessing: true);
            return await GetRefundDetailOrThrowAsync(refundId);
        }

        if (gatewayStatus.Status == GatewayRefundStatus.Pending)
        {
            await ExecuteSerializableTransactionAsync(async () =>
            {
                var current = await LoadRefundForActionAsync(refundId)
                    ?? throw new KeyNotFoundException("Refund not found.");
                EnsureOwner(current, ownerId);
                var updated = await _context.Refunds
                    .Where(item => item.Id == refundId && item.Status == RefundStatus.Failed)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.Status, RefundStatus.Processing)
                        .SetProperty(item => item.GatewayResponseCode, gatewayStatus.ResponseCode));
                if (updated != 1)
                    throw new InvalidOperationException("The refund is no longer Failed.");
            });
            return await GetRefundDetailOrThrowAsync(refundId);
        }

        var mayRetry = await ExecuteSerializableTransactionAsync(async () =>
        {
            var current = await LoadRefundForActionAsync(refundId)
                ?? throw new KeyNotFoundException("Refund not found.");
            EnsureOwner(current, ownerId);
            if (current.Status != RefundStatus.Failed)
                throw new InvalidOperationException("Only Failed refunds can be retried.");

            var updated = await _context.Refunds
                .Where(item => item.Id == refundId && item.Status == RefundStatus.Failed)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, RefundStatus.Processing));
            return updated == 1;
        });

        if (mayRetry)
            await CallGatewayAndApplyResultAsync(refundId, gatewayRequest);

        return await GetRefundDetailOrThrowAsync(refundId);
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
    public Task<PagedResultDto<PendingRefundRequestDto>> GetPendingByOwnerAsync(
        Guid ownerId,
        PaginationParams pagination)
        => GetByOwnerAndStatusAsync(ownerId, RefundStatus.Pending, pagination);

    // ADDED: Failed refunds use the same owner query, so the owner can find and retry them.
    /// <inheritdoc />
    public Task<PagedResultDto<PendingRefundRequestDto>> GetFailedByOwnerAsync(
        Guid ownerId,
        PaginationParams pagination)
        => GetByOwnerAndStatusAsync(ownerId, RefundStatus.Failed, pagination);

    private async Task<PagedResultDto<PendingRefundRequestDto>> GetByOwnerAndStatusAsync(
        Guid ownerId,
        RefundStatus status,
        PaginationParams pagination)
    {
        ValidateId(ownerId, nameof(ownerId));
        ArgumentNullException.ThrowIfNull(pagination);

        var query = _context.Refunds
            .AsNoTracking()
            .Where(item => item.Status == status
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
            .Where(payment => payment.BookingId == bookingId && payment.Status == PaymentStatus.Succeeded)
            .OrderBy(payment => payment.CreatedAt)
            .ToListAsync();
        EnsureAtMostOneSuccessfulPayment(successfulPayments.Count, bookingId);

        var netPaid = await CalculateNetPaidAsync(bookingId);
        var localNow = DateTime.Now;
        var percentage = GetPlayerCancellationRefundPercentage(booking, localNow);
        var payment = successfulPayments.SingleOrDefault();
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

        var calculation = CalculatePlayerCancellationRefund(payment, booking, localNow);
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

    private async Task CallGatewayAndApplyResultAsync(Guid refundId, GatewayRefundRequest request)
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
            await ApplyDefinitiveGatewayResultAsync(refundId, result, RefundStatus.Processing, allowProcessing: false);
    }

    private async Task<bool> ApplyDefinitiveGatewayResultAsync(
        Guid refundId,
        GatewayRefundResult result,
        RefundStatus expectedStatus,
        bool allowProcessing)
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
        else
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
        EnsureAtMostOneSuccessfulPayment(successfulAmounts.Count, bookingId);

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
        Payments payment,
        Bookings booking,
        DateTime localNow)
    {
        var percentage = GetPlayerCancellationRefundPercentage(booking, localNow);
        var requestedAmount = payment.Amount * percentage / 100m;
        return (percentage, requestedAmount);
    }

    private decimal GetPlayerCancellationRefundPercentage(Bookings booking, DateTime localNow)
    {
        var start = GetBookingStart(booking);
        // ASSUMPTION: BookingDate and slot StartTime use server-local time, as in BookingService.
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

    private static DateTime GetBookingStart(Bookings booking)
    {
        if (!booking.BookingDate.HasValue)
            throw new InvalidOperationException("The booking must have a date to calculate its cancellation refund.");

        var startTimes = booking.BookingSlots
            .Where(slot => slot.Slot?.StartTime.HasValue == true)
            .Select(slot => slot.Slot!.StartTime!.Value)
            .ToList();
        if (startTimes.Count == 0)
            throw new InvalidOperationException("The booking has no slot with a start time.");

        return booking.BookingDate.Value.ToDateTime(startTimes.Min());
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
            throw new InvalidOperationException("Only the sport center owner can perform this refund operation.");
    }

    private static void EnsureAtMostOneSuccessfulPayment(int count, Guid bookingId)
    {
        // TEAM-DECISION: D21 treats multiple successful payments for one booking as inconsistent data.
        if (count > 1)
            throw new InvalidOperationException($"Booking {bookingId} has more than one Succeeded payment; this is a data inconsistency.");
    }

    private static void ValidateId(Guid id, string parameterName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("ID must not be empty.", parameterName);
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

    private async Task NotifySafelyAsync(Func<Task> notification, string eventName, Guid refundId)
    {
        try
        {
            await notification();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to send the {EventName} notification for refund {RefundId}.", eventName, refundId);
        }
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
                _logger.LogError(rollbackException, "Rollback failed while handling a refund operation failure.");
            }

            if (ContainsSqlServerDeadlock(exception))
                throw new ConcurrencyConflictException(
                    "The refund operation conflicted with another database transaction. Please retry the request.",
                    exception);
            throw;
        }
    }

    private static bool ContainsSqlServerDeadlock(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException && sqlException.Number == 1205)
                return true;
        }

        return false;
    }
}
