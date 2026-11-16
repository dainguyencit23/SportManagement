
using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IFieldRepository
    {
        Task<Fields?> GetByIdAsync(Guid id);
        Task<Fields?> GetByIdAndOwnerAsync(Guid id, Guid ownerId);
        Task<IEnumerable<Fields>> GetByCenterAsync(Guid sportCenterId);
        Task<(IEnumerable<Fields> Items, int TotalCount)>GetActiveBySportCenterIdAsync(Guid sportCenterId,int pageNumber,int pageSize);
        Task<(IEnumerable<Fields> Items, int TotalCount)>GetActiveAsync(int pageNumber, int pageSize);
        Task<bool> NameExistsAsync(Guid sportCenterId,string fieldName,Guid? excludeFieldId = null);

        Task AddAsync(Fields field);
        Task UpdateAsync(Fields field);

        Task DeleteAsync(Guid id);
    }
}
