namespace SportManagement.Services.Implements;
public sealed class PaymentOptions
{    
    public const string SectionName = "Payment";
    public int PaymentExpiryMinutes { get; set; }
    public void Validate()
    {
        if (PaymentExpiryMinutes <= 0)
            throw new InvalidOperationException("Payment: PaymentExpiryMinutes must be greater than zero");
    }
}
