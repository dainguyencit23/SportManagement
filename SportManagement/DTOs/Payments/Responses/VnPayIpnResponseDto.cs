using System.Text.Json.Serialization;

namespace SportManagement.DTOs.Payments.Responses;

public sealed class VnPayIpnResponseDto
{
    [JsonPropertyName("RspCode")]
    public string RspCode { get; set; } = string.Empty;
    [JsonPropertyName("Message")]
    public string Message { get; set; } = string.Empty;
}
