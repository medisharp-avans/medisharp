using Microsoft.Data.SqlClient;

namespace Server.Tests.TestDb.QueryHelpers
{
    /// <summary>Arrange and assert via the database for the login tests (PRI-03 and PRI-04). Users are found by email.</summary>
    public static class PriQueries
    {
        public static Task SetActiveAsync(string email, bool isActive) =>
            TestDatabase.ExecuteAsync("UPDATE Users SET DeactivatedAt = CASE WHEN @a = 1 THEN NULL ELSE SYSUTCDATETIME() END WHERE Email = @e",
                new SqlParameter("@a", isActive), new SqlParameter("@e", email));

        public static async Task<DateTime?> LastLoginAtAsync(string email)
        {
            var value = (await TestDatabase.QueryAsync("SELECT LastLoginAt FROM Users WHERE Email = @e",
                new SqlParameter("@e", email))).Rows[0][0];
            return value is DBNull ? null : (DateTime)value;
        }

        /// <summary>The refresh tokens of the user that are not revoked and not expired: the open sessions.</summary>
        public static async Task<int> CountActiveSessionsAsync(string email) =>
            Convert.ToInt32((await TestDatabase.QueryAsync(@"
                SELECT COUNT(*) FROM RefreshTokens t JOIN Users u ON u.Id = t.UserId
                WHERE u.Email = @e AND t.RevokedAt IS NULL AND t.ExpiresAt > SYSUTCDATETIME()",
                new SqlParameter("@e", email))).Rows[0][0]);

        public static Task SetLockedOutAsync(string email, bool isLockedOut) =>
            TestDatabase.ExecuteAsync("UPDATE Users SET IsLockedOut = @l, FailedLoginAttempts = @n WHERE Email = @e",
                new SqlParameter("@l", isLockedOut), new SqlParameter("@n", isLockedOut ? AuthService.MaxFailedLogins : 0), new SqlParameter("@e", email));

        /// <summary>True when the account is blocked.</summary>
        public static async Task<bool> IsLockedOutAsync(string email) =>
            (bool)(await TestDatabase.QueryAsync("SELECT IsLockedOut FROM Users WHERE Email = @e",
                new SqlParameter("@e", email))).Rows[0][0];

        /// <summary>The number of wrong passwords in a row.</summary>
        public static async Task<int> FailedLoginAttemptsAsync(string email) =>
            (int)(await TestDatabase.QueryAsync("SELECT FailedLoginAttempts FROM Users WHERE Email = @e",
                new SqlParameter("@e", email))).Rows[0][0];
    }
}
