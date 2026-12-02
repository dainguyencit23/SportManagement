using System.Text.Json.Serialization;

namespace SportManagement.DTOs.Payments.Responses;

/// <summary>Contains the display-only result returned to the browser after a VNPay payment.</summary>
public sealed class VnPayReturnResponseDto
{
    /// <summary>Gets or sets whether the signed result indicates payment success.</summary>
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    /// <summary>Gets or sets the verified application payment identifier, when available.</summary>
    [JsonPropertyName("paymentId")]
    public Guid? PaymentId { get; set; }

    /// <summary>Gets or sets the verified VNPay response code, when available.</summary>
    [JsonPropertyName("responseCode")]
    public string? ResponseCode { get; set; }

    /// <summary>Gets or sets a safe display message.</summary>
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}
