namespace SportManagement.Services.Implements;

/// <summary>Contains payment-service settings.</summary>
public sealed class PaymentOptions
{
    /// <summary>Gets the configuration section name.</summary>
    public const string SectionName = "Payment";

    /// <summary>Gets or sets the number of minutes before a payment expires.</summary>
    public int PaymentExpiryMinutes { get; set; }

    /// <summary>Validates the payment-service settings.</summary>
    /// <exception cref="InvalidOperationException">The configured payment expiry is not positive.</exception>
    public void Validate()
    {
        if (PaymentExpiryMinutes <= 0)
            throw new InvalidOperationException("Payment:PaymentExpiryMinutes must be greater than zero.");
    }
}
