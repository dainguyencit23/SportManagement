namespace SportManagement.DTOs.Payments.Responses;

/// <summary>Contains payment details and the gateway URL needed to complete payment.</summary>
public sealed class CreatePaymentResponseDto
{
    /// <summary>Gets or sets the payment details.</summary>
    public PaymentResponseDto Payment { get; set; } = new();

    /// <summary>Gets or sets the signed payment URL when the payment is pending.</summary>
    public string? PaymentUrl { get; set; }
}
