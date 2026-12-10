using System.Security.Claims;
using Server.Controllers;
using Server.Services.InterFaces;

namespace Server.Middleware
{
    /// <summary>
    /// Refuses every request with a JWT of a blocked account with 423 Locked (AC-BEH-03_3).
    /// A JWT stays valid for a few minutes after it was issued, so without this check a session that was
    /// already open could still read data, for example the medical file, after the account was blocked.
    /// Runs after authentication; requests without a JWT are not affected.
    /// </summary>
    public class AccountLockMiddleware(RequestDelegate next)
    {
        public async Task InvokeAsync(HttpContext context, IAuthService authService)
        {
            if (context.User.Identity?.IsAuthenticated == true
                && int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                && await authService.IsLockedOutAsync(userId))
            {
                context.Response.StatusCode = StatusCodes.Status423Locked;
                await context.Response.WriteAsJsonAsync(AuthenticationController.AccountLockedBody, context.RequestAborted);
                return;
            }

            await next(context);
        }
    }
}
