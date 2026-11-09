namespace SportManagement.DTOs.BookingRecoveries.Requests
{
    public class RecoverySearchCriteriaDto
    {
        public int RecoveryId { get; set; }
        public TimeOnly? PreferredStartTime { get; set; }
        public decimal? MaxPrice { get; set; }
        public int? PreferredSportCenterId { get; set; }
        public int MaxResults { get; set; } = 5;
    }
}
