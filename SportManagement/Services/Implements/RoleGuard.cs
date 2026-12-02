using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Services.Implements
{
    internal static class RoleGuard
    {
        public static bool HasRole(Users user, string role) =>
            user.UserRoles.Any(ur => ur.Role != null &&
                string.Equals(ur.Role.RoleName, role, StringComparison.OrdinalIgnoreCase));

        public static async Task<Users> RequireActiveAsync(
            IUserRepository repo, Guid userId, string role, string message)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("Invalid user ID.");

            var user = await repo.GetByIdAsync(userId);   // already loads UserRoles + Role
            if (user == null || user.Status != UserStatus.Active || !HasRole(user, role))
                throw new UnauthorizedAccessException(message);

            return user;
        }
    }
}