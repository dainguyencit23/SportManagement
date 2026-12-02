namespace SportManagement.Services.Implements;

/// <summary>Configuration for cancellation refund percentages and Processing reconciliation.</summary>
public sealed class RefundPolicyOptions
{
    /// <summary>Gets the configuration section name.</summary>
    public const string SectionName = "RefundPolicy";

    /// <summary>Gets or sets the percentage tiers selected by hours remaining before booking start.</summary>
    public List<RefundPolicyTierOptions> PlayerCancellationTiers { get; set; } = new();

    /// <summary>Gets or sets the minimum age in minutes before a Processing refund is reconciled.</summary>
    public int ProcessingReconciliationAgeMinutes { get; set; }
}

/// <summary>A percentage applied when the booking has at least the configured hours remaining.</summary>
public sealed class RefundPolicyTierOptions
{
    /// <summary>Gets or sets the minimum hours remaining for this tier.</summary>
    public decimal MinimumHoursBeforeStart { get; set; }

    /// <summary>Gets or sets the refund percentage for this tier, from zero through one hundred.</summary>
    public decimal RefundPercentage { get; set; }
}