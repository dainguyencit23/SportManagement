namespace SportManagement.Services.Implements;

public sealed class VnPayOptions
{
    public string Provider { get; set; } = "Mock";
    public string TmnCode { get; set; } = string.Empty;
    public string HashSecret { get; set; } = string.Empty;
    public string PayUrl { get; set; } = string.Empty;
    public string ReturnUrl { get; set; } = string.Empty;
    public string? FrontendReturnUrl { get; set; }
    public string IpnUrl { get; set; } = string.Empty;
    public string? MerchantApiUrl { get; set; }
    public bool SendDuplicateIpn { get; set; }
    public bool ForceBadSignature { get; set; }
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(TmnCode))
            throw new InvalidOperationException("PaymentGateway: TmnCode must be configured");
        if (string.IsNullOrWhiteSpace(HashSecret))
            throw new InvalidOperationException("PaymentGateway: HashSecret must be configured");
        ValidateUrl(PayUrl, "PaymentGateway: PayUrl");
        ValidateUrl(ReturnUrl, "PaymentGateway: ReturnUrl");
        ValidateUrl(IpnUrl, "PaymentGateway: IpnUrl");
        if (!string.IsNullOrWhiteSpace(MerchantApiUrl))
            ValidateUrl(MerchantApiUrl, "PaymentGateway: MerchantApiUrl");
    }

    private static void ValidateUrl(string value, string settingName)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException($"{settingName} must be an absolute HTTP or HTTPS URL.");
        }
    }
}