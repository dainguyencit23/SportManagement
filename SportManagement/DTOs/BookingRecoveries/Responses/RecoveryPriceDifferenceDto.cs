namespace SportManagement.DTOs.BookingRecoveries.Responses
{
    public class RecoveryPriceDifferenceDto
    {
        // ADDED: Document recovery price difference values and their signed adjustment convention.
        /// <summary>The rounded price of the original field for the booking's slots.</summary>
        public decimal OriginalPrice { get; set; }
        /// <summary>The rounded price of the replacement field for the same slots.</summary>
        public decimal NewPrice { get; set; }
        /// <summary>Replacement price minus original price; positive = additional payment, negative = refund of the difference only, zero = none.</summary>
        public decimal Difference { get; set; }
        /// <summary>The adjustment category corresponding to the signed difference.</summary>
        public RecoveryAdjustmentType AdjustmentType { get; set; }
    }

    public enum RecoveryAdjustmentType
    {
        None,
        AdditionalPayment,
        Refund
    }
}
