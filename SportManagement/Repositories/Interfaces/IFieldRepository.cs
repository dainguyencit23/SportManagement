using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public enum RecoverySearchArea
    {
        SameCenter = 0,
        SameWard = 1,
        SameProvince = 2
    }

    public interface IFieldRepository
    {
        Task<Fields?> GetByIdAsync(Guid id);
        Task<Fields?> GetByIdWithCenterNoTrackingAsync(Guid id);
        Task<Fields?> GetByIdAndOwnerAsync(Guid id, Guid ownerId);
        Task<IEnumerable<Fields>> GetByCenterAsync(Guid sportCenterId);
        Task<(IEnumerable<Fields> Items, int TotalCount)> GetActiveBySportCenterIdAsync(Guid sportCenterId, int pageNumber, int pageSize, string? fieldType = null);
        Task<(IEnumerable<Fields> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize, string? fieldType = null);
        Task<bool> NameExistsAsync(Guid sportCenterId, string fieldName, Guid? excludeFieldId = null);
        Task<bool> HasUpcomingConfirmedBookingsAsync(Guid fieldId);
        Task AddAsync(Fields field);
        Task UpdateAsync(Fields field);
        Task DeleteAsync(Guid id);
        Task<List<Fields>> GetRecoveryCandidatesAsync(string fieldType, DateOnly bookingDate, List<Guid> slotIds, Guid excludeFieldId, DateTime utcNow, RecoverySearchArea area, Guid originSportCenterId, string? originWardCode, string? originProvinceCode);
    }
}
