namespace SportManagement.Models
{
    public enum WardType
    {
        Ward = 1,         
        Commune = 2,      
        SpecialZone = 3    
    }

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
