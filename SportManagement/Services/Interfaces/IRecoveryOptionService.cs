using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    /// <summary>Finds, scores, stores, and validates replacement options for a booking recovery (Figures 5, 22 and 27).</summary>
    public interface IRecoveryOptionService
    {
        /// <summary>Finds replacement fields for the recovery's booking, scores them, and saves the top options.</summary>
        /// <param name="recovery">A saved recovery whose booking is still affected.</param>
        /// <param name="criteria">Optional filters; MaxResults limits how many options are saved.</param>
        /// <returns>The saved options, highest score first; empty when no candidate exists.</returns>
        /// <exception cref="KeyNotFoundException">The booking does not exist.</exception>
        /// <exception cref="InvalidOperationException">The booking has no date, no slots, or no valid field price.</exception>
        Task<IEnumerable<RecoveryOptionDto>> GenerateOptionsAsync(
            BookingRecoveries recovery,
            RecoverySearchCriteriaDto criteria);

        /// <summary>Returns the recovery's Available options that are still bookable and match the criteria.</summary>
        /// <param name="recoveryId">The recovery identifier.</param>
        /// <param name="criteria">Optional price and sport center filters.</param>
        /// <returns>The matching options, highest score first.</returns>
        Task<IEnumerable<RecoveryOptionDto>> SearchAsync(
            Guid recoveryId,
            RecoverySearchCriteriaDto criteria);

        /// <summary>Gets one option of a recovery.</summary>
        /// <returns>The option, or null when it does not exist or belongs to another recovery.</returns>
        Task<RecoveryOptionDto?> GetByIdAsync(
            Guid recoveryId,
            Guid optionId);

        /// <summary>Returns whether the option belongs to the recovery.</summary>
        Task<bool> BelongsToRecoveryAsync(
            Guid recoveryId,
            Guid optionId);

        /// <summary>Returns whether the player can still select the option right now.</summary>
        /// <remarks>
        /// Checks the option and recovery status, the offer deadline, and the replacement field's slot availability.
        /// This check is advisory; the final check runs inside the accept transaction.
        /// </remarks>
        Task<bool> IsSelectableAsync(
            Guid recoveryId,
            Guid optionId);

        /// <summary>Calculates the rule-based score (0-100) of an option.</summary>
        /// <param name="optionId">The option identifier.</param>
        /// <param name="criteria">A preferred sport center counts the same as the original sport center.</param>
        /// <exception cref="KeyNotFoundException">The option or its booking does not exist.</exception>
        Task<decimal> CalculateScoreAsync(
            Guid optionId,
            RecoverySearchCriteriaDto criteria);

        /// <summary>Marks the recovery's Available options as Expired once its deadline has passed.</summary>
        /// <param name="recoveryId">The recovery identifier.</param>
        /// <param name="currentTime">The local time compared with the recovery deadline.</param>
        /// <remarks>Changes are tracked on the shared context and saved, so callers may run this inside their transaction.</remarks>
        Task ExpireOptionsAsync(
            Guid recoveryId,
            DateTime currentTime);
    }
}
