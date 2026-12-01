/*
 * Canonicalizes and signs VNPay request/callback parameters shared by the mock and future sandbox adapter.
 * The mock follows VNPay's HMAC-SHA512 signing shape; no live VNPay endpoint or merchant account is contacted here.
 * A real sandbox adapter must retain this encoding and comparison behavior when assembling query parameters.
 */
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace SportManagement.Services.Implements;

/// <summary>Builds and verifies VNPay HMAC-SHA512 signatures over vnp_ parameters.</summary>
public static class VnPaySignature
{
    /// <summary>Creates a VNPay-style uppercase hexadecimal HMAC-SHA512 signature.</summary>
    /// <param name="parameters">The vnp_ parameters to sign; secure-hash fields and empty values are omitted.</param>
    /// <param name="hashSecret">The configured secret key; it is used only for the HMAC and is never logged.</param>
    /// <returns>The 128-character uppercase hexadecimal HMAC-SHA512 signature.</returns>
    /// <exception cref="ArgumentException">The parameter source or hash secret is missing or invalid.</exception>
    public static string CreateSignature(IEnumerable<KeyValuePair<string, string>> parameters, string hashSecret)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentException.ThrowIfNullOrWhiteSpace(hashSecret);

        var canonicalData = BuildCanonicalData(parameters);
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(hashSecret));
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(canonicalData));
        return Convert.ToHexString(hashBytes);
    }

    /// <summary>Validates an incoming VNPay parameter set and compares its signature in constant time.</summary>
    /// <param name="parameters">The raw callback or mock-page parameters, including vnp_SecureHash.</param>
    /// <param name="hashSecret">The configured signing secret; callers validate configuration before invoking this method.</param>
    /// <returns>True only when the parameter set is acceptable and its signature matches.</returns>
    public static bool VerifySignature(
        IReadOnlyDictionary<string, string>? parameters,
        string hashSecret)
    {
        if (parameters is null || parameters.Count == 0 || string.IsNullOrWhiteSpace(hashSecret))
            return false;

        var entries = parameters.ToList();
        if (entries.Any(parameter => string.IsNullOrWhiteSpace(parameter.Key)) ||
            entries.Select(parameter => parameter.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Count)
        {
            return false;
        }

        var suppliedSignature = entries
            .Where(parameter => string.Equals(parameter.Key, "vnp_SecureHash", StringComparison.Ordinal))
            .Select(parameter => parameter.Value)
            .SingleOrDefault();
        if (string.IsNullOrWhiteSpace(suppliedSignature))
            return false;

        var amountText = entries
            .Where(parameter => string.Equals(parameter.Key, "vnp_Amount", StringComparison.Ordinal))
            .Select(parameter => parameter.Value)
            .SingleOrDefault();
        // RULE: Our VND-to-x100 conversion always multiplies whole VND by 100, so a non-multiple cannot come from it.
        if (!long.TryParse(amountText, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var amountX100) ||
            amountX100 <= 0 || amountX100 % 100 != 0)
        {
            return false;
        }

        var expectedSignature = CreateSignature(entries, hashSecret);
        try
        {
            var expectedBytes = Convert.FromHexString(expectedSignature);
            var suppliedBytes = Convert.FromHexString(suppliedSignature.Trim());
            return expectedBytes.Length == suppliedBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Verifies the common signed parameter rules and required payment callback fields.</summary>
    /// <param name="parameters">The raw VNPay callback parameters, including signature and amount.</param>
    /// <param name="hashSecret">The configured signing secret.</param>
    /// <returns>False for an invalid signature or an unacceptable callback parameter set.</returns>
    public static bool VerifyCallbackSignature(
        IReadOnlyDictionary<string, string>? parameters,
        string hashSecret)
    {
        return VerifySignature(parameters, hashSecret) &&
               HasRequiredNames(parameters!, "vnp_TmnCode", "vnp_Amount", "vnp_BankCode", "vnp_BankTranNo",
                   "vnp_CardType", "vnp_OrderInfo", "vnp_PayDate", "vnp_ResponseCode", "vnp_TransactionNo",
                   "vnp_TransactionStatus", "vnp_TxnRef", "vnp_SecureHash") &&
               HasNonEmptyValues(parameters!, "vnp_TmnCode", "vnp_Amount", "vnp_ResponseCode",
                   "vnp_TransactionStatus", "vnp_TxnRef", "vnp_SecureHash");
    }

    /// <summary>Verifies the common signed parameter rules and required payment-link fields.</summary>
    /// <param name="parameters">The raw signed payment-link parameters.</param>
    /// <param name="hashSecret">The configured signing secret.</param>
    /// <returns>False for an invalid signature or an unacceptable payment-link parameter set.</returns>
    public static bool VerifyPaymentLinkSignature(
        IReadOnlyDictionary<string, string>? parameters,
        string hashSecret)
    {
        return VerifySignature(parameters, hashSecret) &&
               HasNonEmptyValues(parameters!, "vnp_Version", "vnp_Command", "vnp_TmnCode", "vnp_Amount",
                   "vnp_CurrCode", "vnp_TxnRef", "vnp_OrderInfo", "vnp_OrderType", "vnp_Locale",
                   "vnp_ReturnUrl", "vnp_IpAddr", "vnp_CreateDate", "vnp_ExpireDate", "vnp_SecureHash");
    }

    /// <summary>Checks that all required parameter names exist, including fields whose values may be empty by protocol.</summary>
    /// <param name="parameters">A parameter set already checked for null names and case-insensitive duplicates.</param>
    /// <param name="requiredNames">The exact VNPay parameter names required in this context.</param>
    /// <returns>True when every required name is present.</returns>
    private static bool HasRequiredNames(
        IReadOnlyDictionary<string, string> parameters,
        params string[] requiredNames)
    {
        return requiredNames.All(requiredName => parameters.Any(parameter =>
            string.Equals(parameter.Key, requiredName, StringComparison.Ordinal)));
    }

    /// <summary>Checks that required protocol fields exist with their exact VNPay names and non-empty values.</summary>
    /// <param name="parameters">A parameter set already checked for null names and case-insensitive duplicates.</param>
    /// <param name="requiredNames">The context-specific parameter names that must be present.</param>
    /// <returns>True when every required field is present and non-empty.</returns>
    private static bool HasNonEmptyValues(
        IReadOnlyDictionary<string, string> parameters,
        params string[] requiredNames)
    {
        return requiredNames.All(requiredName => parameters.Any(parameter =>
            string.Equals(parameter.Key, requiredName, StringComparison.Ordinal) &&
            !string.IsNullOrEmpty(parameter.Value)));
    }

    /// <summary>Adds vnp_SecureHash to a copy of the supplied parameters and builds their encoded query string.</summary>
    /// <param name="parameters">The unsigned VNPay parameter values.</param>
    /// <param name="hashSecret">The configured signing secret.</param>
    /// <returns>A query string with all values URL-encoded and vnp_SecureHash appended.</returns>
    /// <exception cref="ArgumentException">The input parameters or hash secret are invalid.</exception>
    public static string BuildSignedQueryString(
        IReadOnlyDictionary<string, string> parameters,
        string hashSecret)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var signedParameters = parameters.ToDictionary(parameter => parameter.Key, parameter => parameter.Value, StringComparer.Ordinal);
        signedParameters["vnp_SecureHash"] = CreateSignature(signedParameters, hashSecret);
        return BuildQueryString(signedParameters);
    }

    /// <summary>Builds an encoded query string in ordinal key order without changing parameter values.</summary>
    /// <param name="parameters">The parameter names and raw, unencoded values.</param>
    /// <returns>URL-encoded key/value pairs separated by ampersands.</returns>
    public static string BuildQueryString(IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return string.Join("&", parameters
            .OrderBy(parameter => parameter.Key, StringComparer.Ordinal)
            .Select(parameter => $"{UrlEncode(parameter.Key)}={UrlEncode(parameter.Value)}"));
    }

    /// <summary>Applies VNPay sample-compatible UTF-8 URL encoding to one key or value.</summary>
    /// <param name="value">The raw parameter key or value.</param>
    /// <returns>The URL-encoded string used in the signature data and query.</returns>
    public static string UrlEncode(string value)
    {
        return HttpUtility.UrlEncode(value, Encoding.UTF8);
    }

    /// <summary>Creates the canonical byte-source text that VNPay hashes.</summary>
    /// <param name="parameters">Raw parameter values supplied by the caller.</param>
    /// <returns>The URL-encoded canonical sequence in the format key=value&amp;key=value.</returns>
    private static string BuildCanonicalData(IEnumerable<KeyValuePair<string, string>> parameters)
    {
        // 1. Drop vnp_SecureHash, vnp_SecureHashType, and empty values so the signature never signs itself.
        var includedParameters = parameters
            .Where(parameter =>
                parameter.Key.StartsWith("vnp_", StringComparison.Ordinal) &&
                !string.Equals(parameter.Key, "vnp_SecureHash", StringComparison.Ordinal) &&
                !string.Equals(parameter.Key, "vnp_SecureHashType", StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(parameter.Value))
            .ToList();

        // 2. Sort parameter names ordinally, matching VNPay's byte-stable key ordering.
        var sortedParameters = includedParameters.OrderBy(parameter => parameter.Key, StringComparer.Ordinal);

        // 3. URL-encode each key and value as UTF-8 using the encoding used by VNPay's .NET sample.
        var encodedPairs = sortedParameters.Select(parameter =>
            $"{UrlEncode(parameter.Key)}={UrlEncode(parameter.Value)}");

        // 4. Join pairs with '&'. Worked example: raw Amount=40000000 and OrderInfo="Court A" become
        //    vnp_Amount=40000000&vnp_OrderInfo=Court+A after ordinal sorting and UTF-8 URL encoding.
        // 5. HMAC-SHA512 with HashSecret is performed by CreateSignature over this exact UTF-8 text.
        // 6. CreateSignature converts the resulting digest to uppercase hexadecimal.
        // Any changed signed value (for example changing vnp_Amount) changes the digest; constant-time comparison
        // prevents a signature mismatch from revealing how many leading bytes matched.
        return string.Join("&", encodedPairs);
    }
}
