using System.Text.Json.Serialization;

namespace SportManagement.DTOs.Payments.Responses;

public sealed class VnPayReturnResponseDto
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }
    [JsonPropertyName("paymentId")]
    public Guid? PaymentId { get; set; }
    [JsonPropertyName("responseCode")]
    public string? ResponseCode { get; set; }
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}
