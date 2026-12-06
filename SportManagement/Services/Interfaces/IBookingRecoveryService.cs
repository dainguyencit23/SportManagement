using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    public interface IBookingRecoveryService
    {
        Task<RecoveryOptionResponseDto> CreateRecoveryAsync(Guid userId, CreateBookingRecoveryDto request);
        Task<RecoveryOptionResponseDto?> GetRecoveryOptionsAsync(Guid recoveryId, Guid userId, RecoverySearchCriteriaDto criteria);
        Task<RecoveryResultDto> AcceptAsync(Guid userId, AcceptRecoveryDto request);
        Task<RecoveryResultDto> RejectAsync(Guid userId, RejectRecoveryDto request);
        Task<BookingRecoveries?> GetByIdAsync(Guid recoveryId, Guid userId);
        Task ExpireRecoveriesAsync(DateTime currentTime);
        Task<bool> HasActiveRecoveryAsync(Guid bookingId);
    }
}
