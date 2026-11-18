using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.Refunds.Responses;

namespace SportManagement.Services.Interfaces;

public interface IRefundService
{
    Task<RefundResponseDto> RequestRefundAsync(Guid userId, RefundRequestDto request);
    Task<RefundResponseDto?> GetByIdAsync(Guid refundId);
    Task<IEnumerable<RefundResponseDto>> GetByPaymentIdAsync(Guid paymentId);
    Task ApproveAsync(Guid refundId, Guid adminId);
    Task RejectAsync(Guid refundId, Guid adminId, string reason);
    Task ProcessRefundAsync(Guid refundId);
    Task<decimal> CalculateRefundAmountAsync(Guid paymentId);
}
