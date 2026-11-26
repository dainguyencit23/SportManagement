using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum BookingRecoveryStatus
    {
        Pending = 1,
        OptionsAvailable = 2,
        AwaitingUserConfirmation = 3,
        Recovered = 4,
        Rejected = 5,
        Expired = 6,
        Cancelled = 7,
        Failed = 8
    }

    public class BookingRecoveries
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid BookingId { get; set; }
        [ForeignKey(nameof(BookingId))]
        public virtual Bookings? Booking { get; set; }
        public string? Reason { get; set; }
        public BookingRecoveryStatus? Status { get; set; } = BookingRecoveryStatus.Pending;
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ExpiresAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public virtual ICollection<RecoveryOptions> RecoveryOptions { get; set; } = new List<RecoveryOptions>();
        public virtual ICollection<Notifications> Notifications { get; set; } = new List<Notifications>();
    }
}
