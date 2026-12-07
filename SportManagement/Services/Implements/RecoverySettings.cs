namespace SportManagement.Services.Implements
{
    public class RecoverySettings
    {
        public const string SectionName = "Recovery";
        public int MaxOptions { get; set; } = 3;
        public double SameCenterWeight { get; set; } = 40;
        public double PriceWeight { get; set; } = 30;
        public double QualityWeight { get; set; } = 30;
        public double DefaultQualityScore { get; set; } = 0.5;
        public int ExpireBeforeStartMinutes { get; set; } = 0;
        public int JobIntervalSeconds { get; set; } = 60;
        public int StaleClaimMinutes { get; set; } = 15;
        public int RefundRetryIntervalMinutes { get; set; } = 10;
        public int RefundRetryWindowHours { get; set; } = 72;
    }
}
