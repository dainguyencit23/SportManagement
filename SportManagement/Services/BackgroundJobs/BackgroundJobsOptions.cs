namespace SportManagement.Services.BackgroundJobs;

/// <summary>Configuration for periodic background maintenance jobs.</summary>
public sealed class BackgroundJobsOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "BackgroundJobs";

    /// <summary>Gets or sets whether background maintenance jobs are enabled.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets the delay before the first job tick, in seconds.</summary>
    public int InitialDelaySeconds { get; set; } = 10;

    /// <summary>Gets or sets the interval between payment-expiry ticks, in seconds.</summary>
    public int PaymentExpiryIntervalSeconds { get; set; } = 60;

    /// <summary>Gets or sets the interval between refund-reconciliation ticks, in seconds.</summary>
    public int RefundReconciliationIntervalSeconds { get; set; } = 300;

    /// <summary>Gets or sets the interval between pending-booking-expiry ticks, in seconds.</summary>
    public int BookingExpiryIntervalSeconds { get; set; } = 300;

    // ADDED: Figure 28 expires overdue recovery offers on its own schedule.
    /// <summary>Gets or sets the interval between recovery-expiry ticks, in seconds.</summary>
    public int RecoveryExpiryIntervalSeconds { get; set; } = 60;

    // ADDED: Figure 28 marks overdue Active holds as Expired on its own schedule.
    /// <summary>Gets or sets the interval between hold-expiry ticks, in seconds.</summary>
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
