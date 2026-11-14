namespace SportManagement.DTOs.BookingRecoveries.Response
{
    public class RecoveryPriceDifferenceDto
    {
        public decimal OriginalPrice { get; set; }
        public decimal NewPrice { get; set; }
        public decimal Difference { get; set; }
        public RecoveryAdjustmentType AdjustmentType { get; set; }
    }

    public enum RecoveryAdjustmentType
    {
        None,
        AdditionalPayment,
        Refund
    }
}
