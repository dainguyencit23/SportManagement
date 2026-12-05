namespace SportManagement.DTOs.AdminUnits
{
    public class ProvinceDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>City (Thành phố) or Province (Tỉnh).</summary>
        public string Type { get; set; } = string.Empty;
    }

    public class WardDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>Ward (Phường), Commune (Xã) or SpecialZone (Đặc khu).</summary>
        public string Type { get; set; } = string.Empty;
        public string ProvinceCode { get; set; } = string.Empty;
    }

    /// <summary>A ward with its province, used to show a center's full location.</summary>
    public sealed record WardLocation(string WardCode, string WardName, string ProvinceCode, string ProvinceName);
}
