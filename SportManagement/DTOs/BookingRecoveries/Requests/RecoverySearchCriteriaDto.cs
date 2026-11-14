using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.BookingRecoveries.Requests
{
    public class RecoverySearchCriteriaDto
    {
        [Required(ErrorMessage = "RecoveryId is required")]
        public Guid RecoveryId { get; set; }
        public TimeOnly? PreferredStartTime { get; set; }
        public decimal? MaxPrice { get; set; }
        public Guid? PreferredSportCenterId { get; set; }
        public int MaxResults { get; set; } = 5;
    }
}
