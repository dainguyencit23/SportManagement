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
        Task<FieldClosureResultDto> CloseAsync(Guid fieldId, Guid ownerId, string reason);
        Task ReactivateAsync(Guid fieldId, Guid ownerId);
    }
}
