namespace SportManagement.DTOs.BookingRecoveries.Requests
{
    public class CreateBookingRecoveryDto
    {
        public int BookingId {  get; set; }
        public string Reason {  get; set; }
        public string? Description { get; set; }
    }
}
