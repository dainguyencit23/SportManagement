using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SportManagement.Data;
using SportManagement.DTOs.AdminUnits;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    // RULE: Provinces and Wards are seeded reference data that the app never changes, so one snapshot is cached.
    public class AdminUnitService : IAdminUnitService
    {
        private const string CacheKey = "admin-units:v1";
        private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(12);

        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;

        public AdminUnitService(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        public async Task<IReadOnlyList<ProvinceDto>> GetProvincesAsync() => (await GetSnapshotAsync()).Provinces;

        public async Task<IReadOnlyList<WardDto>> GetWardsAsync(string provinceCode)
        {
            var snapshot = await GetSnapshotAsync();
            return snapshot.WardsByProvince.TryGetValue(provinceCode?.Trim() ?? string.Empty, out var wards)
                ? wards
                : throw new KeyNotFoundException("Province not found.");
        }

        public async Task<WardLocation?> FindWardAsync(string? wardCode)
        {
            if (string.IsNullOrWhiteSpace(wardCode))
                return null;
            return (await GetSnapshotAsync()).WardByCode.TryGetValue(wardCode.Trim(), out var ward) ? ward : null;
        }

        public async Task<IReadOnlyDictionary<string, WardLocation>> GetWardLookupAsync() => (await GetSnapshotAsync()).WardByCode;

        private async Task<Snapshot> GetSnapshotAsync()
        {
            if (_cache.TryGetValue(CacheKey, out Snapshot? cached) && cached != null)
                return cached;

            var provinces = await _context.Provinces.AsNoTracking().OrderBy(p => p.Code).ToListAsync();
            // RULE: Sorted in memory with Vietnamese rules (the database collation does not sort diacritics correctly):
            // wards first, then communes, then special zones, each by name.
            var vietnamese = StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), ignoreCase: true);
            var wards = (await _context.Wards.AsNoTracking().ToListAsync())
                .OrderBy(w => w.Type).ThenBy(w => w.Name, vietnamese).ToList();
            var provinceNames = provinces.ToDictionary(p => p.Code, p => p.Name);

            var snapshot = new Snapshot(
                provinces.Select(p => new ProvinceDto { Code = p.Code, Name = p.Name, Type = p.Type.ToString() }).ToList(),
                wards.GroupBy(w => w.ProvinceCode).ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<WardDto>)g.Select(w => new WardDto
                    {
                        Code = w.Code,
                        Name = w.Name,
                        Type = w.Type.ToString(),
                        ProvinceCode = w.ProvinceCode
                    }).ToList()),
                wards.ToDictionary(
                    w => w.Code,
                    w => new WardLocation(w.Code, w.Name, w.ProvinceCode, provinceNames.GetValueOrDefault(w.ProvinceCode, string.Empty))));

            // ASSUMPTION: An empty table means the seed script was not run yet; do not cache that so seeding works without a restart.
            if (provinces.Count > 0)
                _cache.Set(CacheKey, snapshot, CacheDuration);
            return snapshot;
        }

        private sealed record Snapshot(
            IReadOnlyList<ProvinceDto> Provinces,
            IReadOnlyDictionary<string, IReadOnlyList<WardDto>> WardsByProvince,
            IReadOnlyDictionary<string, WardLocation> WardByCode);
    }
}
