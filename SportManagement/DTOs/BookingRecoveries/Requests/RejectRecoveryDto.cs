using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.BookingRecoveries.Requests
{
    public class RejectRecoveryDto
    {
        [Required(ErrorMessage = "RecoveryId is required")]
        public Guid RecoveryId { get; set; }
        public string? Reason { get; set; }
    }
}
