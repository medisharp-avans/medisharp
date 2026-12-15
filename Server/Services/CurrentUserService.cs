using System.Security.Claims;
using Server.Extensions;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Services
{
    /// <summary>Reads the logged in user from the claims of the JWT of the running request.</summary>
    public class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
    {
        /// <inheritdoc />
        public CurrentUser? Get()
        {
            var principal = httpContextAccessor.HttpContext?.User;
            if (principal?.Identity?.IsAuthenticated != true || !principal.TryGetUserId(out var userId))
                return null;

            if (!Enum.TryParse<UserRole>(principal.FindFirstValue(ClaimTypes.Role), out var role))
                return null;

            // The JWT carries the email address as the name claim (see AuthService)
            return new CurrentUser(userId, principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty, role);
        }
    }
}
