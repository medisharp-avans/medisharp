using Server.Models.Enums;

namespace Server.Services.InterFaces
{
    public record CurrentUser(int UserId, string Email, UserRole Role);

    /// <summary>Gives the logged in user of the running request, for example for the audit trail.</summary>
    public interface ICurrentUserService
    {
        /// <summary>
        /// The logged in user, or <c>null</c> when there is no request (background work)
        /// or the request has no valid JWT (for example the login itself).
        /// </summary>
        CurrentUser? Get();
    }
}
