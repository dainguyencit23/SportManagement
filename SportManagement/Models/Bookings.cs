using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum BookingStatus
    {
        Pending = 1,
        Confirmed = 2,
        RecoveryRequired = 3,
        Completed = 4,
        Cancelled = 5,
        Expired = 6,
        NoShow = 7
    }
    public class Bookings
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid UserId { get; set; }
        [ForeignKey(nameof(UserId))]
        public virtual Users? User { get; set; }
        [Required]
        public Guid FieldId { get; set; }
        [ForeignKey(nameof(FieldId))]
        public virtual Fields? Field { get; set; }
        public DateOnly? BookingDate { get; set; }
        [Column(TypeName = "decimal(15,2)")]
        public decimal TotalPrice { get; set; } = 0m;
        public BookingStatus Status { get; set; } = BookingStatus.Pending;
        public string? CheckInCode { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CancelledAt { get; set; }
        public bool PaidAtVenue { get; set; }
        public DateTime? CheckedInAt { get; set; }
        public string? CancellationReason { get; set; }
        public virtual ICollection<BookingSlots> BookingSlots { get; set; } = new List<BookingSlots>();
        public virtual ICollection<BookingServices> BookingServices { get; set; } = new List<BookingServices>();
        public virtual ICollection<Payments> Payments { get; set; } = new List<Payments>();
        public virtual ICollection<BookingRecoveries> BookingRecoveries { get; set; } = new List<BookingRecoveries>();
        public virtual ICollection<Reviews> Reviews { get; set; } = new List<Reviews>();
        public virtual ICollection<Notifications> Notifications { get; set; } = new List<Notifications>();
    }
}
