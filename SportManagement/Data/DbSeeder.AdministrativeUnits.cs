using Microsoft.EntityFrameworkCore;
using SportManagement.Models;

namespace SportManagement.Data;

public static partial class DbSeeder
{
    // The 34 provinces and cities after the 1 July 2025 reorganisation.
    private static readonly (string Code, string Name, ProvinceType Type)[] ProvinceData =
    {
        ("01", "Thành phố Hà Nội", ProvinceType.City),
        ("04", "Tỉnh Cao Bằng", ProvinceType.Province),
        ("08", "Tỉnh Tuyên Quang", ProvinceType.Province),
        ("11", "Tỉnh Điện Biên", ProvinceType.Province),
        ("12", "Tỉnh Lai Châu", ProvinceType.Province),
        ("14", "Tỉnh Sơn La", ProvinceType.Province),
        ("15", "Tỉnh Lào Cai", ProvinceType.Province),
        ("19", "Tỉnh Thái Nguyên", ProvinceType.Province),
        ("20", "Tỉnh Lạng Sơn", ProvinceType.Province),
        ("22", "Tỉnh Quảng Ninh", ProvinceType.Province),
        ("24", "Tỉnh Bắc Ninh", ProvinceType.Province),
        ("25", "Tỉnh Phú Thọ", ProvinceType.Province),
        ("31", "Thành phố Hải Phòng", ProvinceType.City),
        ("33", "Tỉnh Hưng Yên", ProvinceType.Province),
        ("37", "Tỉnh Ninh Bình", ProvinceType.Province),
        ("38", "Tỉnh Thanh Hóa", ProvinceType.Province),
        ("40", "Tỉnh Nghệ An", ProvinceType.Province),
        ("42", "Tỉnh Hà Tĩnh", ProvinceType.Province),
        ("44", "Tỉnh Quảng Trị", ProvinceType.Province),
        ("46", "Thành phố Huế", ProvinceType.City),
        ("48", "Thành phố Đà Nẵng", ProvinceType.City),
        ("51", "Tỉnh Quảng Ngãi", ProvinceType.Province),
        ("52", "Tỉnh Gia Lai", ProvinceType.Province),
        ("56", "Tỉnh Khánh Hòa", ProvinceType.Province),
        ("66", "Tỉnh Đắk Lắk", ProvinceType.Province),
        ("68", "Tỉnh Lâm Đồng", ProvinceType.Province),
        ("75", "Tỉnh Đồng Nai", ProvinceType.Province),
        ("79", "Thành phố Hồ Chí Minh", ProvinceType.City),
        ("80", "Tỉnh Tây Ninh", ProvinceType.Province),
        ("82", "Tỉnh Đồng Tháp", ProvinceType.Province),
        ("86", "Tỉnh Vĩnh Long", ProvinceType.Province),
        ("91", "Tỉnh An Giang", ProvinceType.Province),
        ("92", "Thành phố Cần Thơ", ProvinceType.City),
        ("96", "Tỉnh Cà Mau", ProvinceType.Province),
    };

    // A small set of wards so sport centers can be created in a fresh database. It is NOT the full list:
    // import the official ward list for production. Wards are only seeded when the Wards table is empty,
    // so an imported list is never mixed with this one.
    private static readonly (string Code, string Name, string ProvinceCode)[] WardData =
    {
        ("00004", "Phường Ba Đình", "01"),
        ("00070", "Phường Hoàn Kiếm", "01"),
        ("00103", "Phường Long Biên", "01"),
        ("00166", "Phường Cầu Giấy", "01"),
        ("00226", "Phường Đống Đa", "01"),
        ("00292", "Phường Hai Bà Trưng", "01"),
        ("20194", "Phường Hải Châu", "48"),
        ("20227", "Phường Thanh Khê", "48"),
        ("20263", "Phường An Hải", "48"),
        ("20305", "Phường Ngũ Hành Sơn", "48"),
        ("26734", "Phường Tân Định", "79"),
        ("26740", "Phường Sài Gòn", "79"),
        ("26743", "Phường Bến Thành", "79"),
        ("26800", "Phường Thủ Đức", "79"),
        ("26944", "Phường Bình Thạnh", "79"),
        ("27094", "Phường Phú Nhuận", "79"),
        ("27139", "Phường Tân Sơn Nhất", "79"),
        ("31120", "Phường Ninh Kiều", "92"),
        ("31153", "Phường Cái Khế", "92"),
    };

    private static async Task SeedAdministrativeUnitsAsync(AppDbContext context, ILogger logger)
    {
        var existingProvinces = await context.Provinces.Select(p => p.Code).ToListAsync();
        var missingProvinces = ProvinceData.Where(p => !existingProvinces.Contains(p.Code)).ToList();
        if (missingProvinces.Count > 0)
        {
            context.Provinces.AddRange(missingProvinces.Select(p => new Province { Code = p.Code, Name = p.Name, Type = p.Type }));
            await context.SaveChangesAsync();
            logger.LogInformation("Seeded {Count} provinces.", missingProvinces.Count);
        }

        if (await context.Wards.AnyAsync())
            return;

        context.Wards.AddRange(WardData.Select(w => new Ward { Code = w.Code, Name = w.Name, Type = WardType.Ward, ProvinceCode = w.ProvinceCode }));
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} sample wards. Import the official ward list for production.", WardData.Length);
    }
}
