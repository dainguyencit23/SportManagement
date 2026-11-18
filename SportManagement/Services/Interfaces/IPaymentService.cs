using SportManagement.DTOs.Payments.Requests;
using SportManagement.DTOs.Payments.Responses;

namespace SportManagement.Services.Interfaces;

public interface IPaymentService
{
    Task<PaymentResultDto> CreatePaymentAsync(Guid userId, CreatePaymentDto request);
    Task<PaymentResponseDto?> GetByIdAsync(Guid paymentId);
    Task<IEnumerable<PaymentResponseDto>> GetByBookingIdAsync(Guid bookingId);
    Task<PaymentResultDto> ConfirmPaymentAsync(Guid paymentId, string transactionReference);
    Task<PaymentResultDto> HandleGatewayCallbackAsync(PaymentCallbackDto callback);
    Task CancelPendingPaymentAsync(Guid paymentId);
    Task MarkExpiredPaymentsAsync(DateTime currentTime);
}
