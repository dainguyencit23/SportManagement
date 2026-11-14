using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.BookingRecoveries.Requests
{
    public class AcceptRecoveryDto
    {
        [Required(ErrorMessage = "RecoveryId is required")]
        public Guid RecoveryId { get; set; }
        public Guid SelectedOptionId { get; set; }
    }
}
