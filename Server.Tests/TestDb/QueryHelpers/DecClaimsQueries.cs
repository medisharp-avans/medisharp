using Microsoft.EntityFrameworkCore;
using Server.Models.Claims;
using Server.Tests.Utils;

namespace Server.Tests.TestDb.QueryHelpers
{
    /// <summary>Arrange and assert via the database for the end-to-end tests of DEC-01. Claims are found by policy number.</summary>
    public static class DecClaimsQueries
    {
        private const string Purpose = "ClaimPolicyNumbers";

        // The policy number is stored encrypted, so the claim cannot be found in SQL: decrypt and compare here.
        private static async Task<Claim> FindAsync(string policyNumber)
        {
            await using var context = TestDatabase.CreateDbContext();
            var claims = await context.Set<Claim>().AsNoTracking().ToListAsync();
            return claims.Single(c => TestEncryptionService.Decrypt(context, c.EncryptedPolicyNumber, Purpose) == policyNumber);
        }

        /// <summary>The id of the claim, which the overview shows as claim number.</summary>
        public static async Task<int> ClaimIdAsync(string policyNumber) =>
            (await FindAsync(policyNumber)).Id;

        /// <summary>True when the claim belongs to a batch and has a submit date.</summary>
        public static async Task<bool> IsSubmittedAsync(string policyNumber)
        {
            var claim = await FindAsync(policyNumber);
            return claim.BatchId != null && claim.SubmittedAt != null;
        }

        /// <summary>The number of batches that were submitted.</summary>
        public static async Task<int> CountBatchesAsync() =>
            Convert.ToInt32((await TestDatabase.QueryAsync("SELECT COUNT(*) FROM claim_batches")).Rows[0][0]);

        /// <summary>The id of the batch the claim belongs to.</summary>
        public static async Task<int> BatchIdAsync(string policyNumber) =>
            (await FindAsync(policyNumber)).BatchId!.Value;
    }
}
