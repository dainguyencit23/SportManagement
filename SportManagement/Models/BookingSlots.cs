using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace SportManagement.Models
{
    public class BookingSlots
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid BookingId { get; set; }
        [ForeignKey(nameof(BookingId))]
        public virtual Bookings? Booking { get; set; }

        [Required]
        public Guid SlotId { get; set; }
        [ForeignKey(nameof(SlotId))]
        public virtual TimeSlots? Slot { get; set; }
    }
}