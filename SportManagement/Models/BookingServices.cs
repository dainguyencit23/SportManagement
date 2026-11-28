using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public class BookingServices
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid BookingId { get; set; }
        [ForeignKey(nameof(BookingId))]
        public virtual Bookings? Booking { get; set; }
        [Required]
        public Guid ServiceId { get; set; }
        [ForeignKey(nameof(ServiceId))]
        public virtual Services? Service { get; set; }
        public int? Quantity { get; set; } = 1;
        [Column(TypeName = "decimal(15,2)")]
        public decimal? Price { get; set; } = 0;
    }
}
