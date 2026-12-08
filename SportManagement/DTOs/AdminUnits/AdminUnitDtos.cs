namespace SportManagement.DTOs.AdminUnits
{
    public class ProvinceDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
    }

    public class WardDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string ProvinceCode { get; set; } = string.Empty;
    }

    public sealed record WardLocation(string WardCode, string WardName, string ProvinceCode, string ProvinceName);
}
