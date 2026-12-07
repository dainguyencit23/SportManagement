namespace SportManagement.Services.Implements
{
    public class RecoverySettings
    {
        public const string SectionName = "Recovery";
        // Maximum number of options stored per affected booking
        public int MaxOptions { get; set; } = 3;
        // Scoring weights (Fig 5: same center 40%, price 30%, quality 30%)
        public double SameCenterWeight { get; set; } = 40;
        public double PriceWeight { get; set; } = 30;
        public double QualityWeight { get; set; } = 30;
        // Quality score (0..1) for centers with no reviews
        public double DefaultQualityScore { get; set; } = 0.5;
        // ExpiresAt = booking start time - this many minutes. 0 = exactly at the start time (per the spec)
        public int ExpireBeforeStartMinutes { get; set; } = 0;
        // Interval of the expiry job (Fig 28)
        public int JobIntervalSeconds { get; set; } = 60;

        // A recovery in AwaitingUserConfirmation (collecting payment / swapping field) past its expiry + this many minutes
        // is considered stuck and is handled by the expiry job.
        public int StaleClaimMinutes { get; set; } = 15;

        // Retry refunds for bookings cancelled by recovery: runs every N minutes, only for recoveries closed in the last N hours
        public int RefundRetryIntervalMinutes { get; set; } = 10;
        public int RefundRetryWindowHours { get; set; } = 72;
    }
}
