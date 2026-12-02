using System.Security.Claims;

namespace SportManagement.Extensions;

// ADDED: Controllers read the signed-in user's id from the JWT through this helper instead of parsing claims themselves.
/// <summary>Reads the signed-in user's identity from the JWT claims.</summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>Gets the id of the signed-in user from the NameIdentifier claim that AuthService writes into the token.</summary>
    /// <param name="user">The controller's <c>User</c>.</param>
    /// <returns>The user's id.</returns>
    /// <exception cref="UnauthorizedAccessException">The request has no valid user id; the global handler returns 401.</exception>
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        // RULE: The JWT OnTokenValidated event already rejects tokens without a valid id, so this only fails on endpoints missing [Authorize].
        return user.TryGetUserId(out var userId)
            ? userId
            : throw new UnauthorizedAccessException("You must be signed in to perform this operation.");
    }

    /// <summary>Tries to get the signed-in user's id; use it on endpoints that also allow anonymous callers.</summary>
    /// <param name="user">The controller's <c>User</c>.</param>
    /// <param name="userId">The user's id, or <see cref="Guid.Empty"/> when the caller is anonymous.</param>
    /// <returns><see langword="true"/> when the caller is signed in with a valid id.</returns>
    public static bool TryGetUserId(this ClaimsPrincipal user, out Guid userId)
    {
        userId = Guid.Empty;
        return user.Identity?.IsAuthenticated == true
            && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
