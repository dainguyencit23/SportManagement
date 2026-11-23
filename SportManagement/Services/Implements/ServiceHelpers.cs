using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace SportManagement.Services.Implements
{
    internal static class PhoneRules
    {
        public const int MaxLength = 20;
        private static readonly Regex Format = new(@"^(?=.*[0-9])\+?[0-9\s\-().]{8,20}$", RegexOptions.Compiled);

        public static bool IsValid(string phone)
        {
            return phone.Length <= MaxLength && Format.IsMatch(phone);
        }

        public static void Validate(string phone)
        {
            if (phone.Length > MaxLength)
                throw new ArgumentException($"Phone number must not exceed {MaxLength} characters.");

            if (!Format.IsMatch(phone))
                throw new ArgumentException("Phone number format is invalid.");
        }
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