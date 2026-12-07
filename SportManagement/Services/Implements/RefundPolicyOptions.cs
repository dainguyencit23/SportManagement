namespace SportManagement.Services.Implements;

public sealed class RefundPolicyOptions
{
    public const string SectionName = "RefundPolicy";
    public List<RefundPolicyTierOptions> PlayerCancellationTiers { get; set; } = new();
    public int ProcessingReconciliationAgeMinutes { get; set; }
}

public sealed class RefundPolicyTierOptions
{
    public decimal MinimumHoursBeforeStart { get; set; }
    public decimal RefundPercentage { get; set; }
}