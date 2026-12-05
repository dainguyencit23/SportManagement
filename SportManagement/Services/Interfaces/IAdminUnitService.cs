using SportManagement.DTOs.AdminUnits;

namespace SportManagement.Services.Interfaces
{
    /// <summary>Read-only Vietnamese administrative units (provinces and wards), cached in memory.</summary>
    public interface IAdminUnitService
    {
        Task<IReadOnlyList<ProvinceDto>> GetProvincesAsync();
        /// <summary>Wards of one province; throws KeyNotFoundException for an unknown province code.</summary>
        Task<IReadOnlyList<WardDto>> GetWardsAsync(string provinceCode);
        /// <summary>The ward and its province, or null when the code is empty or unknown.</summary>
        Task<WardLocation?> FindWardAsync(string? wardCode);
        /// <summary>All wards by code, for mapping many centers at once.</summary>
        Task<IReadOnlyDictionary<string, WardLocation>> GetWardLookupAsync();
    }
}
