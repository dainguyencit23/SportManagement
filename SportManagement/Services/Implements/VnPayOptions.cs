/*
 * Holds VNPay adapter settings bound from the PaymentGateway configuration section.
 * Mock mode uses harmless local values; provider URLs and merchant credentials are only used by adapters.
 * Moving to the sandbox requires supplying real values through user-secrets or deployment secrets, never source control.
 */
namespace SportManagement.Services.Implements;

/// <summary>Contains provider selection and VNPay-shaped settings used by the mock and future sandbox adapter.</summary>
public sealed class VnPayOptions
{
    /// <summary>Gets or sets the adapter provider; Mock is the only implemented provider.</summary>
    public string Provider { get; set; } = "Mock";

    /// <summary>Gets or sets the merchant code sent as vnp_TmnCode.</summary>
    public string TmnCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the HMAC-SHA512 signing secret; this value must never be logged.</summary>
    public string HashSecret { get; set; } = string.Empty;

    /// <summary>Gets or sets the absolute mock-page URL or future VNPay sandbox payment base URL.</summary>
    public string PayUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the absolute application return endpoint URL used after a mock decision.</summary>
    public string ReturnUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional absolute frontend URL the browser is redirected to after the return callback.</summary>
    public string? FrontendReturnUrl { get; set; }

    /// <summary>Gets or sets the absolute application IPN endpoint URL used by the mock's signed HTTP GET.</summary>
    public string IpnUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional absolute merchant query/refund API URL for a future sandbox adapter.</summary>
    public string? MerchantApiUrl { get; set; }

    /// <summary>Gets or sets whether the mock sends each payment IPN twice to exercise callback idempotency.</summary>
    public bool SendDuplicateIpn { get; set; }

    /// <summary>Gets or sets whether mock callbacks deliberately use an invalid signature for development testing.</summary>
    public bool ForceBadSignature { get; set; }

    /// <summary>Validates required merchant values and absolute HTTP(S) URLs at adapter use time.</summary>
    /// <exception cref="InvalidOperationException">A required setting is empty or a configured URL is malformed.</exception>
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

    /// <summary>Validates one configured URL without exposing any secret setting in an error.</summary>
    /// <param name="value">The configured absolute URL to validate.</param>
    /// <param name="settingName">The configuration key included in a safe validation error.</param>
    /// <exception cref="InvalidOperationException">The URL is not absolute HTTP or HTTPS.</exception>
    private static void ValidateUrl(string value, string settingName)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException($"{settingName} must be an absolute HTTP or HTTPS URL.");
        }
    }
}
