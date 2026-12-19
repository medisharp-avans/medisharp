using System.Security.Claims;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Middleware
{
    /// <summary>
    /// Checks the account behind every request with a JWT, because a JWT stays valid for a few minutes after it was issued:

    /// Runs after authentication; requests without a JWT are not affected.
    /// </summary>
    public class AccountLockMiddleware(RequestDelegate next)
    {
        public async Task InvokeAsync(HttpContext context, IAuthService authService)
        {
            if (context.User.Identity?.IsAuthenticated == true
                && int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                var state = await authService.GetSessionStateAsync(userId, context.User.FindFirstValue(ClaimTypes.Role));
                if (state != SessionState.Valid)
                {
                    var locked = state == SessionState.Locked;
                    context.Response.StatusCode = locked ? StatusCodes.Status423Locked : StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(
                        locked ? ErrorResponseDTO.AccountLocked : ErrorResponseDTO.SessionEnded, context.RequestAborted);
                    return;
                }
            }

            await next(context);
        }
    }
}
