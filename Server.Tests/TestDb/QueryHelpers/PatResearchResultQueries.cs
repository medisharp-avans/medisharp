using Microsoft.Data.SqlClient;
using Server.Models.Enums;
using Server.Tests.TestDb;

namespace Server.Tests.TestDb.QueryHelpers
{
    public static class PatResearchResultQueries
    {
        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        private static SqlParameter FullNameParam(string fullName) => new("@u", fullName);

        /// <summary>Geeft het PatientId terug op basis van volledige naam (bijv. "Jan Jansen").</summary>
        public static async Task<int> PatientIdAsync(string fullName) =>
            Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT p.Id FROM Patients p JOIN Users u ON u.Id = p.UserId WHERE CONCAT(u.FirstName, ' ', u.LastName) = @u",
                FullNameParam(fullName))).Rows[0][0]);

        /// <summary>Geeft het UserId terug op basis van e-mailadres.</summary>
        public static async Task<int> UserIdByEmailAsync(string email) =>
            Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT Id FROM Users WHERE Email = @email",
                new SqlParameter("@email", email))).Rows[0][0]);

        /// <summary>Geeft het eerste onderzoeksuitslag-ID voor een patiënt op naam.</summary>
        public static async Task<int?> FirstResearchResultIdForPatientAsync(string patientFullName)
        {
            var table = await TestDatabase.QueryAsync(
                @"SELECT TOP 1 r.id
                  FROM research_results r
                  JOIN Patients p ON p.Id = r.patient_id
                  JOIN Users u ON u.Id = p.UserId
                  WHERE CONCAT(u.FirstName, ' ', u.LastName) = @u
                  ORDER BY r.id ASC",
                FullNameParam(patientFullName));

            return table.Rows.Count == 0 ? null : Convert.ToInt32(table.Rows[0][0]);
        }

        /// <summary>Geeft het eerste onderzoeksuitslag-ID voor een patiënt op e-mailadres.</summary>
        public static async Task<int?> FirstResearchResultIdByEmailAsync(string email)
        {
            var table = await TestDatabase.QueryAsync(
                @"SELECT TOP 1 r.id
                  FROM research_results r
                  JOIN Patients p ON p.Id = r.patient_id
                  JOIN Users u ON u.Id = p.UserId
                  WHERE u.Email = @email
                  ORDER BY r.id ASC",
                new SqlParameter("@email", email));

            return table.Rows.Count == 0 ? null : Convert.ToInt32(table.Rows[0][0]);
        }

        /// <summary>Telt het aantal onderzoeksuitslagen van een patiënt op naam.</summary>
        public static async Task<int> CountResearchResultsOfPatientAsync(string patientFullName) =>
            Convert.ToInt32((await TestDatabase.QueryAsync(
                @"SELECT COUNT(*)
                  FROM research_results r
                  JOIN Patients p ON p.Id = r.patient_id
                  JOIN Users u ON u.Id = p.UserId
                  WHERE CONCAT(u.FirstName, ' ', u.LastName) = @u",
                FullNameParam(patientFullName))).Rows[0][0]);

        /// <summary>Telt het aantal onderzoeksuitslagen in totaal.</summary>
        public static async Task<int> CountResearchResultsAsync() =>
            Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT COUNT(*) FROM research_results")).Rows[0][0]);

        /// <summary>
        /// Maakt een onderzoeksuitslag aan voor een patiënt en specialist (met lokale tijd omgerekend naar UTC)
        /// en geeft het aangemaakte ID terug.
        /// </summary>
        public static async Task<int> CreateResearchResultAsync(
            string patientFullName,
            string enteredByEmail,
            string type,
            string value,
            string note,
            ResearchResultStatus status,
            DateTime releasedAtLocal)
        {
            var releasedAtUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(releasedAtLocal, DateTimeKind.Unspecified),
                DutchTimeZone);

            var table = await TestDatabase.QueryAsync(
                @"INSERT INTO research_results (patient_id, entered_by_id, type, value, note, status, released_at)
                  OUTPUT INSERTED.id
                  VALUES (@p, @by, @type, @val, @note, @status, @released);",
                new SqlParameter("@p", await PatientIdAsync(patientFullName)),
                new SqlParameter("@by", await UserIdByEmailAsync(enteredByEmail)),
                new SqlParameter("@type", type),
                new SqlParameter("@val", value),
                new SqlParameter("@note", note),
                new SqlParameter("@status", status.ToString()),
                new SqlParameter("@released", releasedAtUtc));

            return Convert.ToInt32(table.Rows[0][0]);
        }

        /// <summary>Verwijdert onderzoeksuitslagen (en eventuele bijlagen) voor de opgegeven patiënt.</summary>
        public static async Task DeleteResearchResultsOfPatientAsync(string patientFullName)
        {
            var patientId = await PatientIdAsync(patientFullName);

            await TestDatabase.ExecuteAsync(
                @"DELETE a
                  FROM Attachments a
                  JOIN research_results r ON r.id = a.ResearchResultId
                  WHERE r.patient_id = @p;

                  DELETE FROM research_results
                  WHERE patient_id = @p;",
                new SqlParameter("@p", patientId));
        }
    }
}
