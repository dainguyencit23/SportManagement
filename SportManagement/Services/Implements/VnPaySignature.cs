using System.Security.Cryptography;
using System.Text;
using System.Web;
namespace SportManagement.Services.Implements;

public static class VnPaySignature
{
    public static string CreateSignature(IEnumerable<KeyValuePair<string, string>> parameters, string hashSecret)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentException.ThrowIfNullOrWhiteSpace(hashSecret);
        var canonicalData = BuildCanonicalData(parameters);
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(hashSecret));
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(canonicalData));
        return Convert.ToHexString(hashBytes);
    }

    public static bool VerifySignature(IReadOnlyDictionary<string, string>? parameters, string hashSecret)
    {
        if (parameters is null || parameters.Count == 0 || string.IsNullOrWhiteSpace(hashSecret))
            return false;
        var entries = parameters.ToList();
        if (entries.Any(parameter => string.IsNullOrWhiteSpace(parameter.Key)) || entries.Select(parameter => parameter.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Count)
            return false;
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
        if (!long.TryParse(amountText, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var amountX100) || amountX100 <= 0 || amountX100 % 100 != 0)
            return false;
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

    public static bool VerifyCallbackSignature(IReadOnlyDictionary<string, string>? parameters, string hashSecret)
    {
        return VerifySignature(parameters, hashSecret) &&
               HasRequiredNames(parameters!, "vnp_TmnCode", "vnp_Amount", "vnp_BankCode", "vnp_BankTranNo",
                   "vnp_CardType", "vnp_OrderInfo", "vnp_PayDate", "vnp_ResponseCode", "vnp_TransactionNo",
                   "vnp_TransactionStatus", "vnp_TxnRef", "vnp_SecureHash") &&
               HasNonEmptyValues(parameters!, "vnp_TmnCode", "vnp_Amount", "vnp_ResponseCode",
                   "vnp_TransactionStatus", "vnp_TxnRef", "vnp_SecureHash");
    }

    public static bool VerifyPaymentLinkSignature(IReadOnlyDictionary<string, string>? parameters, string hashSecret)
    {
        return VerifySignature(parameters, hashSecret) && HasNonEmptyValues(parameters!, "vnp_Version", "vnp_Command", "vnp_TmnCode", "vnp_Amount", "vnp_CurrCode", "vnp_TxnRef", "vnp_OrderInfo", "vnp_OrderType", "vnp_Locale", "vnp_ReturnUrl", "vnp_IpAddr", "vnp_CreateDate", "vnp_ExpireDate", "vnp_SecureHash");
    }

    private static bool HasRequiredNames(IReadOnlyDictionary<string, string> parameters, params string[] requiredNames)
    {
        return requiredNames.All(requiredName => parameters.Any(parameter => string.Equals(parameter.Key, requiredName, StringComparison.Ordinal)));
    }

    private static bool HasNonEmptyValues(IReadOnlyDictionary<string, string> parameters, params string[] requiredNames)
    {
        return requiredNames.All(requiredName => parameters.Any(parameter => string.Equals(parameter.Key, requiredName, StringComparison.Ordinal) && !string.IsNullOrEmpty(parameter.Value)));
    }

    public static string BuildSignedQueryString(IReadOnlyDictionary<string, string> parameters, string hashSecret)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var signedParameters = parameters.ToDictionary(parameter => parameter.Key, parameter => parameter.Value, StringComparer.Ordinal);
        signedParameters["vnp_SecureHash"] = CreateSignature(signedParameters, hashSecret);
        return BuildQueryString(signedParameters);
    }

    public static string BuildQueryString(IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return string.Join("&", parameters.OrderBy(parameter => parameter.Key, StringComparer.Ordinal).Select(parameter => $"{UrlEncode(parameter.Key)}={UrlEncode(parameter.Value)}"));
    }

    public static string UrlEncode(string value)
    {
        return HttpUtility.UrlEncode(value, Encoding.UTF8);
    }

    private static string BuildCanonicalData(IEnumerable<KeyValuePair<string, string>> parameters)
    {
        var includedParameters = parameters
            .Where(parameter =>
                parameter.Key.StartsWith("vnp_", StringComparison.Ordinal) &&
                !string.Equals(parameter.Key, "vnp_SecureHash", StringComparison.Ordinal) &&
                !string.Equals(parameter.Key, "vnp_SecureHashType", StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(parameter.Value))
            .ToList();
        var sortedParameters = includedParameters.OrderBy(parameter => parameter.Key, StringComparer.Ordinal);
        var encodedPairs = sortedParameters.Select(parameter => $"{UrlEncode(parameter.Key)}={UrlEncode(parameter.Value)}");
        return string.Join("&", encodedPairs);
    }
}
