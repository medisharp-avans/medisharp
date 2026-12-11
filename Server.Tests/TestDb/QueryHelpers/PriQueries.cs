using Microsoft.Data.SqlClient;

namespace Server.Tests.TestDb.QueryHelpers
{
    /// <summary>Arrange and assert via the database for the login tests (PRI-03 and PRI-04). Users are found by email.</summary>
    public static class PriQueries
    {
        /// <summary>Activates or deactivates the account.</summary>
        public static Task SetActiveAsync(string email, bool isActive) =>
            TestDatabase.ExecuteAsync("UPDATE Users SET IsActive = @a WHERE Email = @e",
                new SqlParameter("@a", isActive), new SqlParameter("@e", email));

        /// <summary>The moment of the last successful login (UTC), or null when the user never logged in.</summary>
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
    }
}
