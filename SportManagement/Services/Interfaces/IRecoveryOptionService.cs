using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    public interface IRecoveryOptionService
    {
        Task<IEnumerable<RecoveryOptionDto>> GenerateOptionsAsync(BookingRecoveries recovery, RecoverySearchCriteriaDto criteria);

        Task<IEnumerable<RecoveryOptionDto>> SearchAsync(Guid recoveryId, RecoverySearchCriteriaDto criteria);
        Task<RecoveryOptionDto?> GetByIdAsync(Guid recoveryId, Guid optionId);
        Task<bool> BelongsToRecoveryAsync(Guid recoveryId, Guid optionId);
        Task<bool> IsSelectableAsync(Guid recoveryId, Guid optionId);
        Task<decimal> CalculateScoreAsync(Guid optionId, RecoverySearchCriteriaDto criteria);
        Task ExpireOptionsAsync(Guid recoveryId, DateTime currentTime);
    }
}
