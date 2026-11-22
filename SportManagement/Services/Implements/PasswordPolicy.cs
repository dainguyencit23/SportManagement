namespace SportManagement.Services.Implements
{
    internal static class PasswordPolicy
    {
        public const int MinLength = 8;
        public const int MaxLength = 128;

        public static void Validate(string? password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < MinLength)
                throw new ArgumentException($"Password must be at least {MinLength} characters long.");

            if (password.Length > MaxLength)
                throw new ArgumentException($"Password must not exceed {MaxLength} characters.");

            if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
                throw new ArgumentException("Password must contain at least one letter and one digit.");
        }
    }
}