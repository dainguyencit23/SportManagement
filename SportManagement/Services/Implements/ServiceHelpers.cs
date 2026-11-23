using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace SportManagement.Services.Implements
{
    internal static class PhoneRules
    {
        public const int MaxLength = 20;      
        public const int MinDigits = 8;
        public const int MaxDigits = 15;      

        private static readonly Regex Format = new(@"^\+?[0-9\s\-().]+$", RegexOptions.Compiled);

        public static bool IsValid(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone) || phone.Length > MaxLength || !Format.IsMatch(phone))
                return false;

            var digits = CountDigits(phone);
            return digits >= MinDigits && digits <= MaxDigits;
        }

        public static void Validate(string phone)
        {
            if (phone.Length > MaxLength)
                throw new ArgumentException($"Phone number must not exceed {MaxLength} characters.");

            if (!IsValid(phone))
                throw new ArgumentException(
                    $"Phone number must contain {MinDigits} to {MaxDigits} digits.");
        }

        public static string Normalize(string phone)
        {
            var trimmed = phone.Trim();
            var digits = new string(trimmed.Where(char.IsDigit).ToArray());
            return trimmed.StartsWith('+') ? "+" + digits : digits;
        }

        private static int CountDigits(string phone) => phone.Count(char.IsDigit);
    }

    internal static class DbErrors
    {
        public static bool IsUniqueViolation(DbUpdateException ex)
        {
            return ex.InnerException is SqlException sql &&
                   (sql.Number == 2601 || sql.Number == 2627);
        }
    }
}
