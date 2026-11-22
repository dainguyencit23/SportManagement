using FirebaseAdmin;
using FirebaseAdmin.Auth;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class FirebaseTokenValidator : IGoogleTokenValidator
    {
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
    }
}