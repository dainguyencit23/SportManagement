namespace SportManagement.Models
{
    public enum WardType : byte
    {
        Ward = 1,          // Phường
        Commune = 2,       // Xã
        SpecialZone = 3    // Đặc khu
    }

    /// <summary>Ward/commune-level administrative unit (read-only reference data, official 5-digit code).</summary>
    public class Ward
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public WardType Type { get; set; }
        public string ProvinceCode { get; set; } = string.Empty;
        public virtual Province? Province { get; set; }
        public string? PostalCode { get; set; }
    }
}
