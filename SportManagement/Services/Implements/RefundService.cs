using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.Refunds.Responses;
using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class RefundService : IRefundService
{
    private readonly IPaymentRepository _payments;
    private readonly IRefundRepository _refunds;
    private readonly IBookingRepository _bookings;
    private readonly IFieldRepository _fields;
    private readonly IUserRepository _users;
    private readonly IPaymentGateway _gateway;
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationService _notifications;
    private readonly IClock _clock;

    public RefundService(IPaymentRepository payments, IRefundRepository refunds, IBookingRepository bookings, IFieldRepository fields, IUserRepository users, IPaymentGateway gateway, IUnitOfWork unitOfWork, INotificationService notifications, IClock clock)
    {
        _payments = payments;
        _refunds = refunds;
        _bookings = bookings;
        _fields = fields;
        _users = users;
        _gateway = gateway;
        _unitOfWork = unitOfWork;
        _notifications = notifications;
        _clock = clock;
    }

    // Implements Figure 25: calculate succeeded payments less already-refunded payment rows.
    public async Task<decimal> CalculateRefundAmountAsync(Guid paymentId)
    {
        var payment = await _payments.GetByIdAsync(paymentId) ?? throw new ServiceNotFoundException("Payment was not found.");
        var all = await _payments.GetByBookingIdAsync(payment.BookingId);
        var amount = all.Where(x => x.Status == PaymentStatus.Succeeded).Sum(x => (decimal)x.Amount) - all.Where(x => x.Status == PaymentStatus.Refunded).Sum(x => (decimal)x.Amount);
        return Math.Max(0, amount);
    }

    // Implements Figure 25: authorize, create a refund request, and process it.
    public async Task<RefundResponseDto> RequestRefundAsync(Guid userId, RefundRequestDto request)
    {
        var payment = await _payments.GetByIdAsync(request.PaymentId) ?? throw new ServiceNotFoundException("Payment was not found.");
        var booking = await _bookings.GetByIdAsync(payment.BookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        if (!await IsAllowedAsync(booking, userId)) throw new ServiceForbiddenException("You are not authorized to request this refund.");
        // ASSUMPTION: the server-calculated net amount is authoritative; RefundRequestDto.Amount is not trusted for full-booking refunds.
        var amount = await CalculateRefundAmountAsync(payment.Id);
        if (amount <= 0) return ToResponse(null, payment.Id, 0, "No refundable amount remains.");
        var refund = new Refund { PaymentId = payment.Id, Amount = amount, Reason = request.Reason, Status = RefundStatus.Pending, CreatedAt = _clock.UtcNow };
        await _refunds.AddAsync(refund);
        await ProcessRefundAsync(refund.Id);
        return await GetByIdAsync(refund.Id) ?? throw new ServiceNotFoundException("Refund could not be loaded.");
    }

    // Implements Figure 25: retrieve a refund request.
    public async Task<RefundResponseDto?> GetByIdAsync(Guid refundId)
    {
        var refund = await _refunds.GetByIdAsync(refundId);
        return refund is null ? null : ToResponse(refund);
    }

    // Implements Figure 25: retrieve refunds for a payment.
    public async Task<IEnumerable<RefundResponseDto>> GetByPaymentIdAsync(Guid paymentId)
    {
        var refunds = await _refunds.GetByPaymentIdAsync(paymentId);
        return refunds.Select(ToResponse);
    }

    // Implements the minimal safe approval behavior; payout remains ProcessRefundAsync.
    public async Task ApproveAsync(Guid refundId, Guid adminId)
    {
        var refund = await _refunds.GetByIdAsync(refundId) ?? throw new ServiceNotFoundException("Refund was not found.");
        if (refund.Status == RefundStatus.Succeeded) return;
        if (refund.Status != RefundStatus.Pending) throw new ServiceInvalidStateException("Only pending refunds can be approved.");
        // ASSUMPTION: Refund has no admin-audit field, so approval only advances it to processing.
        refund.Status = RefundStatus.Processing;
        await _refunds.UpdateAsync(refund);
    }

    // Implements the minimal safe rejection behavior.
    public async Task RejectAsync(Guid refundId, Guid adminId, string reason)
    {
        var refund = await _refunds.GetByIdAsync(refundId) ?? throw new ServiceNotFoundException("Refund was not found.");
        if (refund.Status == RefundStatus.Succeeded) throw new ServiceInvalidStateException("A completed refund cannot be rejected.");
        refund.Status = RefundStatus.Failed;
        refund.Reason = reason;
        await _refunds.UpdateAsync(refund);
    }

    // Implements Figure 25: process or retry a refund exactly once after success.
    public async Task ProcessRefundAsync(Guid refundId)
    {
        var refund = await _refunds.GetByIdAsync(refundId) ?? throw new ServiceNotFoundException("Refund was not found.");
        if (refund.Status == RefundStatus.Succeeded) return;
        if (refund.Status == RefundStatus.Failed) throw new ServiceInvalidStateException("The refund is not available for processing.");
        var payment = refund.Payment ?? await _payments.GetByIdAsync(refund.PaymentId) ?? throw new ServiceNotFoundException("Payment was not found.");
        var success = await _gateway.RefundAsync(payment.Id, refund.Amount);
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            refund.Status = success ? RefundStatus.Succeeded : RefundStatus.Pending;
            refund.RefundedAt = success ? _clock.UtcNow : null;
            await _refunds.UpdateAsync(refund);
            await _payments.AddAsync(new Payments { BookingId = payment.BookingId, Amount = (double)refund.Amount, PaymentMethod = payment.PaymentMethod, Status = success ? PaymentStatus.Refunded : PaymentStatus.RefundPending, CreatedAt = _clock.UtcNow, PaidAt = success ? _clock.UtcNow : null });
            await _unitOfWork.CommitAsync();
            var booking = await _bookings.GetByIdAsync(payment.BookingId);
            if (booking is not null) await _notifications.NotifyAsync(booking.UserId, booking.Id, success ? "Refund completed" : "Refund pending", success ? "Your refund was completed." : "Your refund requires manual retry.");
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    private async Task<bool> IsAllowedAsync(Bookings booking, Guid userId)
    {
        if (booking.UserId == userId) return true;
        var user = await _users.GetByIdAsync(userId);
        if (user?.UserRoles.Any(x => string.Equals(x.Role?.RoleName, "Admin", StringComparison.OrdinalIgnoreCase)) == true) return true;
        var field = await _fields.GetByIdAsync(booking.FieldId);
        return field?.SportCenter?.OwnerId == userId;
    }

    private RefundResponseDto ToResponse(Refund refund) => ToResponse(refund, refund.PaymentId, (double)refund.Amount, refund.Status.ToString());
    private RefundResponseDto ToResponse(Refund? refund, Guid paymentId, double amount, string message) => new() { PaymentId = paymentId, Amount = amount, Status = refund?.Status ?? RefundStatus.Pending, CreatedAt = refund?.CreatedAt ?? _clock.UtcNow, Message = message };
}
