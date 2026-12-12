using Microsoft.Data.SqlClient;

namespace Server.Tests.TestDb.QueryHelpers
{
    /// <summary>Arrange and assert via the database for the end-to-end tests of DEC-01. Claims are found by policy number.</summary>
    public static class DecClaimsQueries
    {
        /// <summary>The id of the claim, which the overview shows as claim number.</summary>
        public static async Task<int> ClaimIdAsync(string policyNumber) =>
            Convert.ToInt32((await TestDatabase.QueryAsync("SELECT id FROM claims WHERE policy_number = @p",
                new SqlParameter("@p", policyNumber))).Rows[0][0]);

        /// <summary>True when the claim belongs to a batch and has a submit date.</summary>
        public static async Task<bool> IsSubmittedAsync(string policyNumber) =>
            Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT COUNT(*) FROM claims WHERE policy_number = @p AND batch_id IS NOT NULL AND submitted_at IS NOT NULL",
                new SqlParameter("@p", policyNumber))).Rows[0][0]) > 0;

        /// <summary>The number of batches that were submitted.</summary>
        public static async Task<int> CountBatchesAsync() =>
            Convert.ToInt32((await TestDatabase.QueryAsync("SELECT COUNT(*) FROM claim_batches")).Rows[0][0]);

        /// <summary>The id of the batch the claim belongs to.</summary>
        public static async Task<int> BatchIdAsync(string policyNumber) =>
            Convert.ToInt32((await TestDatabase.QueryAsync("SELECT batch_id FROM claims WHERE policy_number = @p",
                new SqlParameter("@p", policyNumber))).Rows[0][0]);
    }
}
