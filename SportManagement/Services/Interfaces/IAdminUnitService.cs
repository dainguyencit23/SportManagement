using SportManagement.DTOs.AdminUnits;

namespace SportManagement.Services.Interfaces
{
    public interface IAdminUnitService
    {
        Task<IReadOnlyList<ProvinceDto>> GetProvincesAsync();
        Task<IReadOnlyList<WardDto>> GetWardsAsync(string provinceCode);
        Task<WardLocation?> FindWardAsync(string? wardCode);
        Task<IReadOnlyDictionary<string, WardLocation>> GetWardLookupAsync();
    }
}
