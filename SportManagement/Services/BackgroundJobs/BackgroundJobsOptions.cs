namespace SportManagement.Services.BackgroundJobs;

public sealed class BackgroundJobsOptions
{
    public const string SectionName = "BackgroundJobs";
    public bool Enabled { get; set; } = true;
    public int InitialDelaySeconds { get; set; } = 10;
    public int PaymentExpiryIntervalSeconds { get; set; } = 60;
    public int RefundReconciliationIntervalSeconds { get; set; } = 300;
    public int BookingExpiryIntervalSeconds { get; set; } = 300;
    public int RecoveryExpiryIntervalSeconds { get; set; } = 60;
    public int HoldExpiryIntervalSeconds { get; set; } = 60;

    internal void Validate()
    {
        if (InitialDelaySeconds < 0)
            throw new InvalidOperationException("BackgroundJobs:InitialDelaySeconds must not be negative.");
        if (PaymentExpiryIntervalSeconds <= 0)
            throw new InvalidOperationException("BackgroundJobs:PaymentExpiryIntervalSeconds must be greater than zero.");
        if (RefundReconciliationIntervalSeconds <= 0)
            throw new InvalidOperationException("BackgroundJobs:RefundReconciliationIntervalSeconds must be greater than zero.");
        if (BookingExpiryIntervalSeconds <= 0)
            throw new InvalidOperationException("BackgroundJobs:BookingExpiryIntervalSeconds must be greater than zero.");
        if (RecoveryExpiryIntervalSeconds <= 0)
            throw new InvalidOperationException("BackgroundJobs:RecoveryExpiryIntervalSeconds must be greater than zero.");
        if (HoldExpiryIntervalSeconds <= 0)
            throw new InvalidOperationException("BackgroundJobs:HoldExpiryIntervalSeconds must be greater than zero.");
    }
}
