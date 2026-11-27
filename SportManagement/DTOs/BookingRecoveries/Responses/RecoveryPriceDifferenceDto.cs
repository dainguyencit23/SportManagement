namespace SportManagement.DTOs.BookingRecoveries.Responses
{
    public class RecoveryPriceDifferenceDto
    {
        public double OriginalPrice { get; set; }
        public double NewPrice { get; set; }
        public double Difference { get; set; }
        public RecoveryAdjustmentType AdjustmentType { get; set; }
    }

    public enum RecoveryAdjustmentType
    {
        None,
        AdditionalPayment,
        Refund
    }
}
