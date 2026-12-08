namespace SportManagement.Models
{
    public enum ProvinceType
    {
        City = 1,
        Province = 2
    }
    public class Province
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public ProvinceType Type { get; set; }
        public string? PostalCodePrefix { get; set; }
        public virtual ICollection<Ward> Wards { get; set; } = new List<Ward>();
    }
}
