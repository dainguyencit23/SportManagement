using SportManagement.DTOs.Page;
using SportManagement.DTOs.Payments.Responses;
using SportManagement.Models;
namespace SportManagement.Services.Interfaces;
public interface IPaymentService
{
    Task<CreatePaymentResponseDto> CreatePaymentAsync(Guid bookingId, Guid userId, PaymentMethod method, string clientIp);
    Task<CreatePaymentResponseDto> CreateRecoveryPaymentAsync(Guid recoveryId, Guid optionId, Guid userId, string clientIp);
    Task<PaymentCallbackResultDto> HandleGatewayCallbackAsync(IReadOnlyDictionary<string, string> parameters);
    Task<int> ExpirePendingAsync();
    Task<PaymentResponseDto> GetByIdAsync(Guid paymentId, Guid requesterId);
    Task<IReadOnlyList<PaymentResponseDto>> GetByBookingIdAsync(Guid bookingId, Guid requesterId);
    Task<PagedResultDto<TransactionHistoryRowDto>> GetTransactionHistoryAsync(Guid userId, PaginationParams pagination);
}
