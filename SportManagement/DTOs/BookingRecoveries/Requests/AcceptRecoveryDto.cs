using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.BookingRecoveries.Requests
{
    public class AcceptRecoveryDto
    {
        [Required(ErrorMessage = "RecoveryId is required")]
        public Guid RecoveryId { get; set; }
        [Required(ErrorMessage = "SelectedOptionId is required")]
        public Guid SelectedOptionId { get; set; }
        public bool AgreeToPayDifference { get; set; }
    }
}
