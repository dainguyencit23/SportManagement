namespace SportManagement.Models
{
    public enum ProvinceType : byte
    {
        City = 1,      // Thành phố trực thuộc trung ương
        Province = 2   // Tỉnh
    }

    /// <summary>Province-level administrative unit (read-only reference data, official 2-digit code).</summary>
    public class Province
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public ProvinceType Type { get; set; }
        public string? PostalCodePrefix { get; set; }
        public virtual ICollection<Ward> Wards { get; set; } = new List<Ward>();
    }
}
