namespace SportManagement.DTOs.Payments.Responses;

public sealed class CreatePaymentResponseDto
{
    public PaymentResponseDto Payment { get; set; } = new();
    public string? PaymentUrl { get; set; }
}
