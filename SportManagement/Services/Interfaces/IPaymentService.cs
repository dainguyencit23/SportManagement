using SportManagement.DTOs.Page;
using SportManagement.DTOs.Payments.Responses;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces;

/// <summary>Creates payments, processes gateway outcomes, and reads payment transaction data.</summary>
public interface IPaymentService
{
    /// <summary>Creates or reuses a VNPay payment for a Pending booking owned by the user.</summary>
    /// <param name="bookingId">The booking identifier.</param>
    /// <param name="userId">The player's identifier.</param>
    /// <param name="method">The supported payment method.</param>
    /// <param name="clientIp">The client's IP address submitted to the gateway.</param>
    /// <returns>Payment details and a fresh signed payment URL.</returns>
    Task<CreatePaymentResponseDto> CreatePaymentAsync(Guid bookingId, Guid userId, PaymentMethod method, string clientIp);

    /// <summary>Creates or reuses a VNPay payment for a recovery option currently claimed by its player.</summary>
    /// <param name="recoveryId">The active recovery identifier.</param>
    /// <param name="optionId">The selected recovery option identifier.</param>
    /// <param name="userId">The player's identifier.</param>
    /// <param name="clientIp">The client's IP address submitted to the gateway.</param>
    /// <returns>Payment details and a fresh signed payment URL.</returns>
    Task<CreatePaymentResponseDto> CreateRecoveryPaymentAsync(
        Guid recoveryId, Guid optionId, Guid userId, string clientIp);

    /// <summary>Verifies and idempotently applies a return or IPN callback.</summary>
    /// <param name="parameters">All callback query parameters required by the gateway verifier.</param>
    /// <returns>A controller-mappable callback outcome.</returns>
    /// <remarks>May throw <see cref="SportManagement.Services.Exceptions.ConcurrencyConflictException"/>; the IPN endpoint must answer with the code that lets the gateway retry.</remarks>
    Task<PaymentCallbackResultDto> HandleGatewayCallbackAsync(IReadOnlyDictionary<string, string> parameters);

    /// <summary>Queries and expires overdue Pending VNPay payments.</summary>
    /// <returns>The number of payments whose state changed.</returns>
    Task<int> ExpirePendingAsync();

    /// <summary>Gets payment details when the requester is the booking's player or sport-center owner.</summary>
    /// <param name="paymentId">The payment identifier.</param>
    /// <param name="requesterId">The requesting player's or sport-center owner's identifier.</param>
    /// <returns>The payment details.</returns>
    Task<PaymentResponseDto> GetByIdAsync(Guid paymentId, Guid requesterId);

    /// <summary>Gets payments when the requester is the booking's player or sport-center owner.</summary>
    /// <param name="bookingId">The booking identifier.</param>
    /// <param name="requesterId">The requesting player's or sport-center owner's identifier.</param>
    /// <returns>The booking's payment details, newest first.</returns>
    Task<IReadOnlyList<PaymentResponseDto>> GetByBookingIdAsync(Guid bookingId, Guid requesterId);

    /// <summary>Gets a user's payments and refunds as separate, newest-first rows.</summary>
    /// <param name="userId">The player's identifier.</param>
    /// <param name="pagination">The requested page and page size.</param>
    /// <returns>A database-paged transaction history.</returns>
    Task<PagedResultDto<TransactionHistoryRowDto>> GetTransactionHistoryAsync(Guid userId, PaginationParams pagination);
}
