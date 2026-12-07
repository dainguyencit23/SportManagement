using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.BookingRecoveries.Requests
{
    public class CreateBookingRecoveryDto
    {
        [Required(ErrorMessage = "BookingId is required")]
        public Guid BookingId { get; set; }
        [Required]
        public string Reason { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}
