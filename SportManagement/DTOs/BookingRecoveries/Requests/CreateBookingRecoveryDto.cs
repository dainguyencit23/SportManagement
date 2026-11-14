using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.BookingRecoveries.Requests
{
    public class CreateBookingRecoveryDto
    {
        [Required(ErrorMessage = "BookingId is required")]
        public Guid BookingId {  get; set; }
        public string Reason {  get; set; }
        public string? Description { get; set; }
    }
}
