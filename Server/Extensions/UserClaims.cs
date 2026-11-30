using System.Security.Claims;

namespace Server.Extensions
{
    public static class ClaimsPrincipalExtensions
    {
        public static bool TryGetUserId(this ClaimsPrincipal user, out int userId)
        {
            return int.TryParse(
                user.FindFirstValue(ClaimTypes.NameIdentifier),
                out userId
            );
        }

        public static string? GetUserRole(this ClaimsPrincipal user)
        {
            return user.FindFirstValue(ClaimTypes.Role);
        }
    }
}