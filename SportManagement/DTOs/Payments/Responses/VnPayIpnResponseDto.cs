using System.Text.Json.Serialization;

namespace SportManagement.DTOs.Payments.Responses;

/// <summary>Contains the acknowledgement returned to a VNPay IPN request.</summary>
public sealed class VnPayIpnResponseDto
{
    /// <summary>Gets or sets the VNPay acknowledgement code.</summary>
    [JsonPropertyName("RspCode")]
    public string RspCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the safe VNPay acknowledgement message.</summary>
    [JsonPropertyName("Message")]
    public string Message { get; set; } = string.Empty;
}
