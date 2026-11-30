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
        /// Retrieves the user's role from the role claim.
        /// </summary>
        /// <param name="user">The authenticated user whose role is being retrieved.</param>
        /// <returns>The user's role, or <c>null</c> if no role claim is present.</returns>
        public static string? GetUserRole(this ClaimsPrincipal user)
        {
            return user.FindFirstValue(ClaimTypes.Role);
        }
    }
}