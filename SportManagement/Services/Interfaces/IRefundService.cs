using SportManagement.DTOs.Page;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.Refunds.Responses;

namespace SportManagement.Services.Interfaces;

public interface IRefundService
{
    Task<RefundDetailDto> CreateAsync(Guid? playerId, CreateRefundRequestDto request);
    Task<bool> CreateRecoveryRefundAsync(Guid bookingId, decimal amount, string reason, string idempotencyKey);
    Task<bool> CreateRecoveryPaymentRefundAsync(Guid paymentId, decimal amount, string reason, string idempotencyKey);
    Task<int> RetryRecoveryRefundsAsync(int maxCount);
    Task<bool> HasRecoveryRefundAsync(string idempotencyKey);
    Task<RefundDetailDto> ApproveAsync(ApproveRefundDto request);
    Task<RefundDetailDto> RejectAsync(RejectRefundDto request);
    Task<RefundDetailDto> RetryFailedAsync(Guid refundId, Guid ownerId);
    Task<int> ReconcileProcessingAsync();
    Task<PagedResultDto<PendingRefundRequestDto>> GetPendingByOwnerAsync(Guid ownerId, PaginationParams pagination);
    Task<PagedResultDto<PendingRefundRequestDto>> GetFailedByOwnerAsync(Guid ownerId, PaginationParams pagination);
    Task<PagedResultDto<PendingRefundRequestDto>> GetResolvedByOwnerAsync(Guid ownerId, PaginationParams pagination);
    Task<decimal> GetNetPaidAsync(Guid bookingId);
    Task<CancellationRefundQuoteDto> GetCancellationRefundQuoteAsync(Guid bookingId);
    Task<IReadOnlyList<RefundDetailDto>> GetByBookingIdAsync(Guid bookingId, Guid requesterId);
    Task<PagedResultDto<RefundDetailDto>> GetByUserIdAsync(Guid userId, PaginationParams pagination);
    Task<bool> CreateDuplicatePaymentRefundAsync(Guid paymentId);
}