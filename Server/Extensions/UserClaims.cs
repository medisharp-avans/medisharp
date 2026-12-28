using System.Security.Claims;

namespace Server.Extensions
{
    /// <summary>
    /// Provides extension methods for retrieving user information from a <see cref="ClaimsPrincipal"/>.
    /// </summary>
    public static class ClaimsPrincipalExtensions
    {
        /// <summary>
        /// Attempts to retrieve the user's ID from the name identifier claim.
        /// </summary>
        /// <param name="user">The authenticated user whose claims are being checked.</param>
        /// <param name="userId">Contains the parsed user ID if successful; otherwise, <c>0</c>.</param>
        /// <returns><c>true</c> if the name identifier claim contains a valid integer; otherwise, <c>false</c>.</returns>
        public static bool TryGetUserId(this ClaimsPrincipal user, out int userId)
        {
            return int.TryParse(
                user.FindFirstValue(ClaimTypes.NameIdentifier),
                out userId
            );
        }

        /// <summary>
        /// Attempts to retrieve the user's ID and role from the authenticated user's claims.
        /// </summary>
        /// <param name="user">The authenticated user whose claims are being checked.</param>
        /// <param name="userId">Contains the parsed user ID if successful; otherwise, <c>0</c>.</param>
        /// <param name="role">Contains the parsed <see cref="UserRole"/> if successful; otherwise, <c>default</c>.</param>
        /// <returns><c>true</c> if both a valid user ID and role claim are present; otherwise, <c>false</c>.</returns>
        public static bool TryGetCaller(this ClaimsPrincipal user, out int userId, out UserRole role)
        {
            role = default;
            return user.TryGetUserId(out userId)
                && Enum.TryParse(user.FindFirstValue(ClaimTypes.Role), out role);
        }
    }
}