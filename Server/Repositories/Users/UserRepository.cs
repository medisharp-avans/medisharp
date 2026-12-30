using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Exceptions;
using Server.Models.Users;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Repositories.Interfaces;
using Server.Repositories.Interfaces.Users;

namespace Server.Repositories.Users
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
                         && u.DeactivatedAt == null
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

        public async Task<UserAccessState?> GetAccessStateAsync(int userId)
        {
            return await _dbSet.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new UserAccessState(u.DeactivatedAt == null, u.IsLockedOut, u.Role))
                .SingleOrDefaultAsync();
        }

        /// <inheritdoc />
        public async Task<(List<UserAccountDTO> Items, int TotalCount)> GetOverviewPageAsync(UserQueryDTO query)
        {
            var users = _dbSet.AsNoTracking();

            if (query.Role is { } role) users = users.Where(u => u.Role == role);
            if (query.IsActive is { } isActive) users = users.Where(u => (u.DeactivatedAt == null) == isActive);

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                // Each word must appear in the first name, last name or email address, so "jan jansen" finds Jan Jansen.
                // LIKE is case-insensitive on SQL Server; the words are parameters, so this is safe from SQL injection.
                foreach (var word in query.Search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var pattern = $"%{EscapeLike(word)}%";
                    users = users.Where(u =>
                        EF.Functions.Like(u.FirstName, pattern, @"\") ||
                        EF.Functions.Like(u.LastName, pattern, @"\") ||
                        EF.Functions.Like(u.Email, pattern, @"\"));
                }
            }

            var totalCount = await users.CountAsync();
            var items = await Sort(users, query.SortBy, query.SortDescending)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(u => new UserAccountDTO
                {
                    Id = u.Id,
                    FirstName = u.FirstName,
                    LastName = u.LastName,
                    Email = u.Email,
                    Role = u.Role,
                    Specialism = u.Role == UserRole.Specialist && u.SpecialistDetails != null
                        ? u.SpecialistDetails.Specialism
                        : null,
                    IsActive = u.DeactivatedAt == null,
                    DeactivatedAt = u.DeactivatedAt,
                    IsLockedOut = u.IsLockedOut,
                    LastLoginAt = u.LastLoginAt,
                })
                .ToListAsync();

            return (items, totalCount);
        }

        /// <inheritdoc />
        public async Task<User?> GetWithRoleDetailsAsync(int userId)
        {
            return await _dbSet
                .Include(u => u.PatientDetails)
                .Include(u => u.SpecialistDetails)
                .Include(u => u.GeneralPractitionerDetails)
                .Include(u => u.AdministrationEmployeeDetails)
                .AsSplitQuery()
                .SingleOrDefaultAsync(u => u.Id == userId);
        }

        /// <inheritdoc />
        public async Task<bool> EmailInUseAsync(string email, int? exceptUserId = null)
        {
            return await _dbSet.AnyAsync(u => u.Email == email && (exceptUserId == null || u.Id != exceptUserId));
        }

        /// <summary>
        /// Saves, and turns a clash on the unique email index into <see cref="DuplicateEmailException"/>:
        /// two administrators can save the same new email address at the same moment, after both checked it was free.
        /// </summary>
        public override async Task SaveChangesAsync()
        {
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql
                                               && sql.Message.Contains("IX_Users_Email"))
            {
                throw new DuplicateEmailException(ex);
            }
        }

        private static IQueryable<User> Sort(IQueryable<User> users, string? sortBy, bool descending)
        {
            var sorted = sortBy?.Trim().ToLowerInvariant() switch
            {
                "name" => descending
                    ? users.OrderByDescending(u => u.LastName).ThenByDescending(u => u.FirstName)
                    : users.OrderBy(u => u.LastName).ThenBy(u => u.FirstName),
                "email" => descending ? users.OrderByDescending(u => u.Email) : users.OrderBy(u => u.Email),
                // The role is stored as text, so this sorts alphabetically on the role name.
                "role" => descending ? users.OrderByDescending(u => u.Role) : users.OrderBy(u => u.Role),
                "status" => descending ? users.OrderBy(u => u.DeactivatedAt == null) : users.OrderByDescending(u => u.DeactivatedAt == null),
                // Users who never logged in stay at the bottom in both directions.
                "lastloginat" => descending
                    ? users.OrderBy(u => u.LastLoginAt == null).ThenByDescending(u => u.LastLoginAt)
                    : users.OrderBy(u => u.LastLoginAt == null).ThenBy(u => u.LastLoginAt),
                _ => users.OrderByDescending(u => u.DeactivatedAt == null).ThenBy(u => u.LastName).ThenBy(u => u.FirstName),
            };

            return sorted.ThenBy(u => u.Id);
        }

        /// <summary>Escapes the LIKE wildcards, so a search for "50%" or "a_b" finds that text literally.</summary>
        private static string EscapeLike(string value) =>
            value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");
    }
}
