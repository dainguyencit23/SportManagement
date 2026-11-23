using FirebaseAdmin;
using FirebaseAdmin.Auth;
using SportManagement.Services.Interfaces;
using System.Text.Json;

namespace SportManagement.Services.Implements
{
    public class FirebaseTokenValidator : IGoogleTokenValidator
    {
        private const string GoogleProvider = "google.com";

        private readonly ILogger<FirebaseTokenValidator> _logger;

        public FirebaseTokenValidator(ILogger<FirebaseTokenValidator> logger)
        {
            _logger = logger;
        }

        public async Task<GoogleUserInfo> ValidateAsync(string idToken)
        {
            if (string.IsNullOrWhiteSpace(idToken))
                throw new UnauthorizedAccessException("Invalid Firebase token.");

            if (FirebaseApp.DefaultInstance == null)
            {
                _logger.LogError("FirebaseApp is not initialized. Google login is unavailable.");
                throw new InvalidOperationException("Google login is not configured.");
            }

            FirebaseToken decodedToken;
            try
            {
                decodedToken = await FirebaseAuth.DefaultInstance.VerifyIdTokenAsync(idToken.Trim());
            }
            catch (Exception ex) when (ex is FirebaseAuthException || ex is ArgumentException)
            {
                throw new UnauthorizedAccessException("Invalid Firebase token.");
            }

            var claims = decodedToken.Claims;

            var email = GetString(claims, "email");
            var emailVerified = GetBool(claims, "email_verified");

            if (!emailVerified || string.IsNullOrWhiteSpace(email))
                throw new UnauthorizedAccessException("Your Google email is not verified.");

            var provider = GetSignInProvider(claims);
            if (!string.Equals(provider, GoogleProvider, StringComparison.Ordinal))
            {
                _logger.LogWarning("Rejected Firebase token with sign-in provider '{Provider}'.", provider);
                throw new UnauthorizedAccessException("This token was not issued by Google sign-in.");
            }

            return new GoogleUserInfo(
                decodedToken.Uid,
                email,
                emailVerified,
                GetString(claims, "name"),
                GetString(claims, "picture"));
        }

        private static string? GetString(IReadOnlyDictionary<string, object> claims, string key)
        {
            return claims.TryGetValue(key, out var value) ? value?.ToString() : null;
        }

        private static bool GetBool(IReadOnlyDictionary<string, object> claims, string key)
        {
            if (!claims.TryGetValue(key, out var value) || value == null)
                return false;

            return value is bool b ? b : bool.TryParse(value.ToString(), out var parsed) && parsed;
        }

        private string? GetSignInProvider(IReadOnlyDictionary<string, object> claims)
        {
            if (!claims.TryGetValue("firebase", out var firebaseClaim) || firebaseClaim == null)
                return null;

            if (firebaseClaim is IDictionary<string, object> dict)
                return dict.TryGetValue("sign_in_provider", out var v1) ? v1?.ToString() : null;

            if (firebaseClaim is IReadOnlyDictionary<string, object> roDict)
                return roDict.TryGetValue("sign_in_provider", out var v2) ? v2?.ToString() : null;

            try
            {
                using var doc = JsonDocument.Parse(firebaseClaim.ToString()!);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("sign_in_provider", out var p))
                    return p.GetString();
            }
            catch (JsonException)
            {
                _logger.LogWarning("Cannot read the firebase claim of type {Type}.",
                    firebaseClaim.GetType().FullName);
            }

            return null;
        }
    }
}