using Microsoft.Data.SqlClient;
using Server.Tests.Utils;

namespace Server.Tests.TestDb.QueryHelpers
{
    public static class ZkhResearchResultQueries
    {
        public static async Task<int?> FindResultIdByTypeAsync(string type)
        {
            var table = await TestDatabase.QueryAsync(
                "SELECT TOP 1 Id FROM research_results WHERE Type = @type ORDER BY Id DESC",
                new SqlParameter("@type", type));

            return table.Rows.Count == 0 ? null : Convert.ToInt32(table.Rows[0]["Id"]);
        }

        public static async Task<string> StatusByIdAsync(int id)
        {
            var table = await TestDatabase.QueryAsync(
                "SELECT Status FROM research_results WHERE Id = @id",
                new SqlParameter("@id", id));

            return table.Rows[0]["Status"].ToString()!;
        }

        public static async Task<int> AttachmentCountByResultIdAsync(int resultId)
        {
            var table = await TestDatabase.QueryAsync(
                "SELECT COUNT(*) FROM Attachments WHERE ResearchResultId = @resultId",
                new SqlParameter("@resultId", resultId));

            return Convert.ToInt32(table.Rows[0][0]);
        }

        public static async Task<bool> ExistsByIdAsync(int id)
        {
            var table = await TestDatabase.QueryAsync(
                "SELECT COUNT(*) FROM research_results WHERE Id = @id",
                new SqlParameter("@id", id));

            return Convert.ToInt32(table.Rows[0][0]) > 0;
        }
    }
}