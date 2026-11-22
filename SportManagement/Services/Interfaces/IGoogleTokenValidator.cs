namespace SportManagement.Services.Interfaces
{
    public record GoogleUserInfo(string Uid, string Email, bool EmailVerified, string? Name, string? Picture);

    public interface IGoogleTokenValidator
    {
        Task<GoogleUserInfo> ValidateAsync(string idToken);
    }
}