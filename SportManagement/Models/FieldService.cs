namespace SportManagement.Models
{
    public class FieldServices
    {
        public Guid FieldId { get; set; }
        public virtual Fields? Field { get; set; }
        public Guid ServiceId { get; set; }
        public virtual Services? Service { get; set; }
    }
}
