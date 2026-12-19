using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;

namespace Server.Repositories.InterFaces
{
    /// <summary>The columns of a user that decide whether a request with a JWT may continue.</summary>
    public record UserAccessState(bool IsActive, bool IsLockedOut, UserRole Role);

    public interface IUserRepository : IRepository<User>
    {
        Task<User?> GetByEmailAsync(string email);

        Task UpdatePasswordHashAsync(User user, string passwordHash);

        Task UpdateLastLoginAsync(User user, DateTime loggedInAt);

        /// <summary>Counts one more wrong password and blocks the account when it reaches <paramref name="maxAttempts"/>.</summary>
        Task RegisterFailedLoginAsync(User user, int maxAttempts);

        /// <summary>Sets the counter of wrong passwords back to zero after a correct password.</summary>
        Task ResetFailedLoginsAsync(User user);

        /// <summary>Stores the hash of a new password reset token; an older link stops working.</summary>
        Task SetPasswordResetTokenAsync(User user, string tokenHash, DateTime expiresAt);

        /// <summary>The user whose password reset token has this hash, or <c>null</c>.</summary>
        Task<User?> GetByPasswordResetTokenHashAsync(string tokenHash);

        /// <summary>
        /// Uses up the reset token: when an active user still has this token and it has not expired at <paramref name="now"/>,
        /// stores the new password, lifts the block, sets the counter of wrong passwords back to zero and removes the token.
        /// Check and update are one database statement, so when the same link is used twice at the same moment only one succeeds.
        /// </summary>
        /// <returns><c>true</c> when this call used up the token; <c>false</c> when it was already used, expired or unknown.</returns>
        Task<bool> ConsumePasswordResetTokenAsync(string tokenHash, string passwordHash, DateTime now);

        Task<UserAccessState?> GetAccessStateAsync(int userId);

        Task<(List<UserAccountDTO> Items, int TotalCount)> GetOverviewPageAsync(UserQueryDTO query);

        /// <summary>The user with the details of its role (patient, specialist, GP, administration), tracked for changes; or <c>null</c>.</summary>
        Task<User?> GetWithRoleDetailsAsync(int userId);

        /// <summary>True when another account than <paramref name="exceptUserId"/> has this email address (case-insensitive), active or not.</summary>
        Task<bool> EmailInUseAsync(string email, int? exceptUserId = null);
    }
}
