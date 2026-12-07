/*
 * Holds VNPay adapter settings bound from the PaymentGateway configuration section.
 * Mock mode uses harmless local values; provider URLs and merchant credentials are only used by adapters.
 * Moving to the sandbox requires supplying real values through user-secrets or deployment secrets, never source control.
 */
namespace SportManagement.Services.Implements;

public sealed class VnPayOptions
{
    // Gets or sets the adapter provider; Mock is the only implemented provider.>
    public string Provider { get; set; } = "Mock";

    // Gets or sets the merchant code sent as vnp_TmnCode.
    public string TmnCode { get; set; } = string.Empty;

    // Gets or sets the HMAC-SHA512 signing secret; this value must never be logged.
    public string HashSecret { get; set; } = string.Empty;

    // Gets or sets the absolute mock-page URL or future VNPay sandbox payment base URL.
    public string PayUrl { get; set; } = string.Empty;

    // Gets or sets the absolute application return endpoint URL used after a mock decision.
    public string ReturnUrl { get; set; } = string.Empty;

    // Gets or sets the optional absolute frontend URL the browser is redirected to after the return callback.
    public string? FrontendReturnUrl { get; set; }

    // Gets or sets the absolute application IPN endpoint URL used by the mock's signed HTTP GET.
    public string IpnUrl { get; set; } = string.Empty;

    // Gets or sets the optional absolute merchant query/refund API URL for a future sandbox adapter.
    public string? MerchantApiUrl { get; set; }

    // Gets or sets whether the mock sends each payment IPN twice to exercise callback idempotency.
    public bool SendDuplicateIpn { get; set; }

    // Gets or sets whether mock callbacks deliberately use an invalid signature for development testing.
    public bool ForceBadSignature { get; set; }

    // Validates required merchant values and absolute HTTP(S) URLs at adapter use time.
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(TmnCode))
            throw new InvalidOperationException("PaymentGateway:TmnCode must be configured.");

        if (string.IsNullOrWhiteSpace(HashSecret))
            throw new InvalidOperationException("PaymentGateway:HashSecret must be configured.");

        ValidateUrl(PayUrl, "PaymentGateway:PayUrl");
        ValidateUrl(ReturnUrl, "PaymentGateway:ReturnUrl");
        ValidateUrl(IpnUrl, "PaymentGateway:IpnUrl");

        if (!string.IsNullOrWhiteSpace(MerchantApiUrl))
            ValidateUrl(MerchantApiUrl, "PaymentGateway:MerchantApiUrl");
    }

    private static void ValidateUrl(string value, string settingName)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException($"{settingName} must be an absolute HTTP or HTTPS URL.");
        }
    }
}
