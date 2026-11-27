using SportManagement.DTOs.Fields;
using SportManagement.DTOs.Page;

namespace SportManagement.Services.Interfaces
{
    public interface IFieldService
    {
        // Public / player: only Active fields of Active centers
        Task<FieldResponseDto?> GetActiveByIdAsync(Guid fieldId);
        Task<PagedResultDto<FieldResponseDto>> GetActiveAsync(PaginationParams parameters, string? fieldType = null);
        Task<PagedResultDto<FieldResponseDto>> GetActiveByCenterAsync(Guid sportCenterId, PaginationParams parameters, string? fieldType = null);

        // Owner (approved owner, own centers only) - Figure 3, 19
        Task<IEnumerable<FieldResponseDto>> GetByCenterForOwnerAsync(Guid sportCenterId, Guid ownerId);   // includes Maintenance
        Task<FieldResponseDto?> GetOwnerFieldAsync(Guid fieldId, Guid ownerId);
        Task<FieldResponseDto> CreateAsync(Guid ownerId, CreateFieldDto request);
        Task<FieldResponseDto> UpdateAsync(Guid fieldId, Guid ownerId, UpdateFieldDto request);
        Task DeleteAsync(Guid fieldId, Guid ownerId);                                                      // soft delete

        // Smart Booking Recovery - Figure 5, 22, 39
        //Task<FieldClosureResultDto> CloseAsync(Guid fieldId, Guid ownerId, string reason);
        Task ReactivateAsync(Guid fieldId, Guid ownerId);
    }
}