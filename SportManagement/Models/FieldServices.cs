namespace SportManagement.Models
{
    // ADDED: Links a field to an add-on service of the same sport center (many-to-many).
    public class FieldServices
    {
        public Guid FieldId { get; set; }
        public virtual Fields? Field { get; set; }
        public Guid ServiceId { get; set; }
        public virtual Services? Service { get; set; }
    }
}
