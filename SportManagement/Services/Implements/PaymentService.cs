using SportManagement.DTOs.Payments.Requests;
using SportManagement.DTOs.Payments.Responses;
using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class PaymentService : IPaymentService
{
    // ASSUMPTION: a pending payment expires after 30 minutes because no payment-expiration setting exists.
    private const int PendingPaymentLifetimeMinutes = 30;
    private readonly IPaymentRepository _payments;
    private readonly IBookingRepository _bookings;
    private readonly IPricingService _pricing;
    private readonly IBookingService _bookingService;
    private readonly IRefundService _refunds;
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationService _notifications;
    private readonly IClock _clock;
    private readonly IPaymentGateway _gateway;

    public PaymentService(IPaymentRepository payments, IBookingRepository bookings, IPricingService pricing, IBookingService bookingService, IRefundService refunds, IUnitOfWork unitOfWork, INotificationService notifications, IClock clock, IPaymentGateway gateway)
    {
        _payments = payments;
        _bookings = bookings;
        _pricing = pricing;
        _bookingService = bookingService;
        _refunds = refunds;
        _unitOfWork = unitOfWork;
        _notifications = notifications;
        _clock = clock;
        _gateway = gateway;
    }

    // Implements Figure 21: validate pending booking and current price before creating payment.
    public async Task<PaymentResultDto> CreatePaymentAsync(Guid userId, CreatePaymentDto request)
    {
        var booking = await _bookings.GetByIdAsync(request.BookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
        if (booking.UserId != userId) throw new ServiceForbiddenException("You do not own this booking.");
        if (booking.Status != BookingStatus.Pending) throw new ServiceInvalidStateException("Only pending bookings can be paid.");
        await _pricing.ValidatePriceAsync(booking.Id, (decimal)request.Amount);
        var payment = new Payments { BookingId = booking.Id, Amount = request.Amount, PaymentMethod = request.PaymentMethod, Status = PaymentStatus.Pending, CreatedAt = _clock.UtcNow };
        await _payments.AddAsync(payment);
        return ToResult(payment, true, "Payment request created.");
    }

    // Implements Figure 23_B: retrieve one payment.
    public async Task<PaymentResponseDto?> GetByIdAsync(Guid paymentId)
    {
        var payment = await _payments.GetByIdAsync(paymentId);
        return payment is null ? null : ToResponse(payment);
    }

    // Implements Figure 23_B: return payment records; callers can exclude refund statuses.
    public async Task<IEnumerable<PaymentResponseDto>> GetByBookingIdAsync(Guid bookingId)
    {
        var payments = await _payments.GetByBookingIdAsync(bookingId);
        return payments.Where(x => x.Status is PaymentStatus.Succeeded or PaymentStatus.Failed).Select(ToResponse);
    }

    // Implements Figure 21 successful gateway branch and is idempotent for repeated confirmations.
    public Task<PaymentResultDto> ConfirmPaymentAsync(Guid paymentId, string transactionReference) =>
        CompleteGatewayResultAsync(paymentId, transactionReference, true);

    // Implements Figure 21 gateway callback branch and is idempotent for repeated callbacks.
    public Task<PaymentResultDto> HandleGatewayCallbackAsync(PaymentCallbackDto callback) =>
        CompleteGatewayResultAsync(callback.PaymentId, callback.TransactionReference, callback.IsSuccessful);

    // Implements Figure 21 payment cancellation branch.
    public async Task CancelPendingPaymentAsync(Guid paymentId)
    {
        var payment = await _payments.GetByIdAsync(paymentId) ?? throw new ServiceNotFoundException("Payment was not found.");
        if (payment.Status != PaymentStatus.Pending) return;
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            payment.Status = PaymentStatus.Cancelled;
            await _payments.UpdateAsync(payment);
            var booking = await _bookings.GetByIdAsync(payment.BookingId);
            if (booking?.Status == BookingStatus.Pending) await _bookingService.RejectAsync(booking.Id, "Payment was cancelled or expired.");
            await _unitOfWork.CommitAsync();
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    // Implements scheduled payment expiry using the supplied currentTime.
    public async Task MarkExpiredPaymentsAsync(DateTime currentTime)
    {
        foreach (var payment in await _payments.GetByStatusAsync(PaymentStatus.Pending))
            if (payment.CreatedAt.AddMinutes(PendingPaymentLifetimeMinutes) <= currentTime)
                await CancelPendingPaymentAsync(payment.Id);
    }

    private async Task<PaymentResultDto> CompleteGatewayResultAsync(Guid paymentId, string transactionReference, bool succeeded)
    {
        if (string.IsNullOrWhiteSpace(transactionReference)) throw new ServiceValidationException("Transaction reference is required.");
        var payment = await _payments.GetByIdAsync(paymentId) ?? throw new ServiceNotFoundException("Payment was not found.");
        if (payment.Status == PaymentStatus.Succeeded) return ToResult(payment, true, "Payment was already confirmed.");
        if (payment.Status is PaymentStatus.Failed or PaymentStatus.Cancelled or PaymentStatus.Refunded or PaymentStatus.RefundPending) return ToResult(payment, false, "Payment was already finalized.");
        if (payment.TransactionReference is not null && payment.TransactionReference != transactionReference) throw new ServiceConflictException("Transaction reference does not match the payment.");
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            payment.TransactionReference = transactionReference;
            succeeded = succeeded && !_gateway.ShouldFailPayments;
            payment.Status = succeeded ? PaymentStatus.Succeeded : PaymentStatus.Failed;
            payment.PaidAt = succeeded ? _clock.UtcNow : null;
            await _payments.UpdateAsync(payment);
            var booking = await _bookings.GetByIdAsync(payment.BookingId) ?? throw new ServiceNotFoundException("Booking was not found.");
            if (succeeded)
            {
                try
                {
                    await _bookingService.ConfirmAsync(booking.Id);
                }
                catch
                {
                    await _bookingService.RejectAsync(booking.Id, "Booking confirmation failed after payment.");
                    var refund = await _refunds.CalculateRefundAmountAsync(payment.Id);
                    if (refund > 0) await _refunds.RequestRefundAsync(booking.UserId, new DTOs.Refunds.Requests.RefundRequestDto { PaymentId = payment.Id, Reason = "Booking confirmation failed." });
                }
            }
            else if (booking.Status == BookingStatus.Pending)
            {
                await _bookingService.RejectAsync(booking.Id, "Payment failed.");
                await _notifications.NotifyAsync(booking.UserId, booking.Id, "Payment failed", "Your payment failed and the booking was cancelled.");
            }
            await _unitOfWork.CommitAsync();
            return ToResult(payment, succeeded, succeeded ? "Payment confirmed." : "Payment failed.");
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    private static PaymentResponseDto ToResponse(Payments p) => new() { Id = p.Id, BookingId = p.BookingId, Amount = p.Amount, PaymentMethod = p.PaymentMethod, Status = p.Status, PaidAt = p.PaidAt, CreatedAt = p.CreatedAt };
    private static PaymentResultDto ToResult(Payments p, bool success, string message) => new() { IsSuccess = success, PaymentId = p.Id, Status = p.Status, Message = message };
}
