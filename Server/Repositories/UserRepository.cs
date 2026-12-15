using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class UserRepository(AppDbContext context) : Repository<User>(context), IUserRepository
    {
        public async Task<User?> GetByEmailAsync(string email)
        {
            // SQL Server vergelijkt standaard hoofdletterongevoelig.
            return await _dbSet.FirstOrDefaultAsync(u => u.Email == email);
        }

        public async Task UpdatePasswordHashAsync(User user, string passwordHash)
        {
            user.PasswordHash = passwordHash;
            await _context.SaveChangesAsync();
        }

        public async Task UpdateLastLoginAsync(User user, DateTime loggedInAt)
        {
            user.LastLoginAt = loggedInAt;
            await _context.SaveChangesAsync();
        }

        public async Task RegisterFailedLoginAsync(User user, int maxAttempts)
        {
            // Counted in the database, so two wrong passwords at the same moment both count.
            await _dbSet.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s
                .SetProperty(u => u.FailedLoginAttempts, u => u.FailedLoginAttempts + 1)
                .SetProperty(u => u.IsLockedOut, u => u.IsLockedOut || u.FailedLoginAttempts + 1 >= maxAttempts));

            // ExecuteUpdate bypasses the change tracker; reload so the caller sees the new values.
            await _context.Entry(user).ReloadAsync();
        }

        public async Task ResetFailedLoginsAsync(User user)
        {
            if (user.FailedLoginAttempts == 0)
                return;

            user.FailedLoginAttempts = 0;
            await _context.SaveChangesAsync();
        }

        public async Task SetPasswordResetTokenAsync(User user, string tokenHash, DateTime expiresAt)
        {
            user.PasswordResetTokenHash = tokenHash;
            user.PasswordResetTokenExpiresAt = expiresAt;
            await _context.SaveChangesAsync();
        }

        public async Task<User?> GetByPasswordResetTokenHashAsync(string tokenHash)
        {
            return await _dbSet.FirstOrDefaultAsync(u => u.PasswordResetTokenHash == tokenHash);
        }

        public async Task<bool> ConsumePasswordResetTokenAsync(string tokenHash, string passwordHash, DateTime now)
        {
            var affected = await _dbSet
                .Where(u => u.PasswordResetTokenHash == tokenHash
                         && u.IsActive
                         && u.PasswordResetTokenExpiresAt != null
                         && u.PasswordResetTokenExpiresAt > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.PasswordHash, passwordHash)
                    .SetProperty(u => u.IsLockedOut, false)
                    .SetProperty(u => u.FailedLoginAttempts, 0)
                    .SetProperty(u => u.PasswordResetTokenHash, (string?)null)
                    .SetProperty(u => u.PasswordResetTokenExpiresAt, (DateTime?)null));

            return affected == 1;
        }

        public async Task<bool> IsLockedOutAsync(int userId)
        {
            return await _dbSet.AnyAsync(u => u.Id == userId && u.IsLockedOut);
        }
    }
}
