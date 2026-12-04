using Server.Models;

namespace Server.Repositories.InterFaces
{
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
        /// Stores the new password, lifts the block, sets the counter of wrong passwords back to zero and removes the reset token, so the link works once.
        /// </summary>
        Task ResetPasswordAsync(User user, string passwordHash);

        /// <summary>True when the user exists and is blocked. Reads only that column.</summary>
        Task<bool> IsLockedOutAsync(int userId);
    }
}
