using SportManagement.DTOs.Page;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.Refunds.Responses;

namespace SportManagement.Services.Interfaces;

/// <summary>Creates, reviews, processes, reconciles, and queries booking refunds.</summary>
public interface IRefundService
{
    /// <summary>Creates a policy-calculated refund for a booking and processes system-initiated refunds immediately.</summary>
    /// <param name="playerId">The booking player for a player cancellation, or null for a trusted system initiator.</param>
    /// <param name="request">The booking, initiator type, and optional reason.</param>
    /// <returns>The created refund and its current status.</returns>
    Task<RefundDetailDto> CreateAsync(Guid? playerId, CreateRefundRequestDto request);

    /// <summary>Approves a pending refund for the sport center owner and then processes it.</summary>
    /// <param name="request">The refund and owner identifiers.</param>
    /// <returns>The refund and its current status.</returns>
    Task<RefundDetailDto> ApproveAsync(ApproveRefundDto request);

    /// <summary>Rejects a pending refund for the sport center owner.</summary>
    /// <param name="request">The refund, owner, and rejection reason.</param>
    /// <returns>The rejected refund.</returns>
    Task<RefundDetailDto> RejectAsync(RejectRefundDto request);

    /// <summary>Manually retries a failed refund after first querying the gateway.</summary>
    /// <param name="refundId">The refund identifier.</param>
    /// <param name="ownerId">The owner of the sport center associated with the booking.</param>
    /// <returns>The refund and its current status.</returns>
    Task<RefundDetailDto> RetryFailedAsync(Guid refundId, Guid ownerId);

    /// <summary>Queries the gateway for old Processing refunds and applies only definitive outcomes.</summary>
    /// <returns>The number of refunds whose status was updated.</returns>
    Task<int> ReconcileProcessingAsync();

    /// <summary>Returns a page of pending refund requests for an owner.</summary>
    /// <param name="ownerId">The sport center owner identifier.</param>
    /// <param name="pagination">The page number and page size.</param>
    /// <returns>A page of pending requests.</returns>
    Task<PagedResultDto<PendingRefundRequestDto>> GetPendingByOwnerAsync(Guid ownerId, PaginationParams pagination);

    /// <summary>Returns a page of failed refunds for an owner, so they can be retried.</summary>
    /// <param name="ownerId">The sport center owner identifier.</param>
    /// <param name="pagination">The page number and page size.</param>
    /// <returns>A page of failed refunds.</returns>
    Task<PagedResultDto<PendingRefundRequestDto>> GetFailedByOwnerAsync(Guid ownerId, PaginationParams pagination);

    /// <summary>Calculates a booking's successful payments less all non-rejected refunds.</summary>
    /// <param name="bookingId">The booking identifier.</param>
    /// <returns>The booking's net paid amount.</returns>
    Task<decimal> GetNetPaidAsync(Guid bookingId);

    /// <summary>Returns a read-only player-cancellation refund quote for a booking.</summary>
    /// <param name="bookingId">The booking identifier.</param>
    /// <returns>The payment, NetPaid, policy percentage, supported status, and calculated refund amount.</returns>
    Task<CancellationRefundQuoteDto> GetCancellationRefundQuoteAsync(Guid bookingId);

    /// <summary>Returns read-only refund history for a booking to its player or sport center owner.</summary>
    /// <param name="bookingId">The booking identifier.</param>
    /// <param name="requesterId">The player or sport center owner requesting the history.</param>
    /// <returns>The booking's refunds, newest first.</returns>
    Task<IReadOnlyList<RefundDetailDto>> GetByBookingIdAsync(Guid bookingId, Guid requesterId);

    /// <summary>Returns a page of read-only refund history for a user.</summary>
    /// <param name="userId">The player's user identifier.</param>
    /// <param name="pagination">The page number and page size.</param>
    /// <returns>A page of the user's refunds, newest first.</returns>
    Task<PagedResultDto<RefundDetailDto>> GetByUserIdAsync(Guid userId, PaginationParams pagination);
}
