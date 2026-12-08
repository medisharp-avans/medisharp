using Microsoft.Data.SqlClient;
using Server.Models.Enums;

namespace Server.Tests.TestDb.QueryHelpers
{
    /// <summary>
    /// Arrange and assert via the database for the audit trail tests (PRI-02).
    /// Lines are added with INSERT: the trigger only refuses UPDATE and DELETE.
    /// </summary>
    public static class AuditTrailQueries
    {
        /// <summary>One line as stored in AuditLogs.</summary>
        public sealed record Line(long Id, DateTime Timestamp, int UserId, string UserEmail, string UserRole,
            string Action, string EntityType, string? EntityId, int? PatientId, string? Details);

        /// <summary>Adds a line for an existing user (found by email), with the role of that user.</summary>
        public static async Task<long> InsertAsync(string userEmail, AuditAction action, string entityType,
            DateTime timestampUtc, string? entityId = null, int? patientId = null, string? details = null)
        {
            // No OUTPUT clause: SQL Server refuses it on a table with an enabled trigger
            var table = await TestDatabase.QueryAsync(@"
                INSERT INTO AuditLogs (Timestamp, UserId, UserEmail, UserRole, Action, EntityType, EntityId, PatientId, Details)
                SELECT @ts, u.Id, u.Email, u.Role, @action, @entityType, @entityId, @patientId, @details
                FROM Users u WHERE u.Email = @email;
                SELECT CAST(SCOPE_IDENTITY() AS bigint) WHERE @@ROWCOUNT = 1;",
                new SqlParameter("@ts", timestampUtc),
                new SqlParameter("@action", action.ToString()),
                new SqlParameter("@entityType", entityType),
                new SqlParameter("@entityId", (object?)entityId ?? DBNull.Value),
                new SqlParameter("@patientId", (object?)patientId ?? DBNull.Value),
                new SqlParameter("@details", (object?)details ?? DBNull.Value),
                new SqlParameter("@email", userEmail));

            Assert.AreEqual(1, table.Rows.Count, $"No user with email {userEmail} to add an audit line for.");
            return Convert.ToInt64(table.Rows[0][0]);
        }

        /// <summary>All lines, oldest first.</summary>
        public static async Task<List<Line>> AllAsync()
        {
            var table = await TestDatabase.QueryAsync(@"
                SELECT Id, Timestamp, UserId, UserEmail, UserRole, Action, EntityType, EntityId, PatientId, Details
                FROM AuditLogs ORDER BY Id");

            return table.Rows.Cast<System.Data.DataRow>().Select(r => new Line(
                Convert.ToInt64(r["Id"]),
                (DateTime)r["Timestamp"],
                Convert.ToInt32(r["UserId"]),
                (string)r["UserEmail"],
                (string)r["UserRole"],
                (string)r["Action"],
                (string)r["EntityType"],
                r["EntityId"] as string,
                r["PatientId"] is DBNull ? null : Convert.ToInt32(r["PatientId"]),
                r["Details"] as string)).ToList();
        }

        /// <summary>The lines that record a view of the audit trail itself, oldest first.</summary>
        public static async Task<List<Line>> AuditTrailViewsAsync() =>
            (await AllAsync()).Where(l => l.Action == nameof(AuditAction.Inzien) && l.EntityType == "AuditLog").ToList();

        /// <summary>The id of a user, found by email.</summary>
        public static async Task<int> UserIdAsync(string email) =>
            Convert.ToInt32((await TestDatabase.QueryAsync("SELECT Id FROM Users WHERE Email = @e",
                new SqlParameter("@e", email))).Rows[0][0]);
    }
}
