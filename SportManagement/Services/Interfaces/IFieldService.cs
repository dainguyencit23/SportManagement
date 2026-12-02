using SportManagement.DTOs.Fields;
using SportManagement.DTOs.Page;

namespace SportManagement.Services.Interfaces
{
    public interface IFieldService
    {
        // player
        Task<FieldResponseDto?> GetActiveByIdAsync(Guid fieldId);
        Task<PagedResultDto<FieldResponseDto>> GetActiveAsync(PaginationParams parameters, string? fieldType = null);
        Task<PagedResultDto<FieldResponseDto>> GetActiveByCenterAsync(Guid sportCenterId, PaginationParams parameters, string? fieldType = null);

        // owner
        Task<IEnumerable<FieldResponseDto>> GetByCenterForOwnerAsync(Guid sportCenterId, Guid ownerId);   
        Task<FieldResponseDto?> GetOwnerFieldAsync(Guid fieldId, Guid ownerId);
        Task<FieldResponseDto> CreateAsync(Guid ownerId, CreateFieldDto request);
        Task<FieldResponseDto> UpdateAsync(Guid fieldId, Guid ownerId, UpdateFieldDto request);
        Task DeleteAsync(Guid fieldId, Guid ownerId);                                                

        // ADDED: Figure 22. Sets the field to Maintenance and creates a booking recovery for each future Confirmed booking.
        /// <summary>Closes an Active field owned by the owner and starts Smart Booking Recovery for its future Confirmed bookings.</summary>
        /// <param name="fieldId">The field to close.</param>
        /// <param name="ownerId">The approved owner of the field's sport center.</param>
        /// <param name="reason">The closure reason (1-500 characters), saved as BookingRecoveries.Reason.</param>
        /// <returns>How many bookings were affected, received offers, were cancelled without a replacement, or failed.</returns>
        /// <exception cref="KeyNotFoundException">The field does not exist or the owner does not own it.</exception>
        /// <exception cref="InvalidOperationException">The field is not Active.</exception>
        Task<FieldClosureResultDto> CloseAsync(Guid fieldId, Guid ownerId, string reason);

        Task ReactivateAsync(Guid fieldId, Guid ownerId);
    }
}