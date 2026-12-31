
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Claims;
using Server.Models.Enums.Claims;

namespace Server.Tests.TestDb.QueryHelpers
{
    /// <summary>Database queries used by the end-to-end tests that complete an appointment.</summary>
    public static class DecQueries
    {
        private const string TreatmentCode = "DEC05-001";

        /// <summary>Gets the appointment ID of the test appointment.</summary>
        public static async Task<int> AppointmentIdAsync(string patient)
        {
            var result = await TestDatabase.QueryAsync(@"
                SELECT TOP (1) a.Id
                FROM Appointments a
                JOIN Patients p ON p.Id = a.PatientId
                JOIN Users u ON u.Id = p.UserId
                JOIN Referrals r ON r.Id = a.ReferralId
                WHERE CONCAT(u.FirstName, ' ', u.LastName) = @patient
                  AND r.TreatmentCode = @treatmentCode
                ORDER BY a.Id DESC;",
                new SqlParameter("@patient", patient),
                new SqlParameter("@treatmentCode", TreatmentCode));

            return Convert.ToInt32(result.Rows[0]["Id"]);
        }

        /// <summary>Gets the claim ID linked to an appointment.</summary>
        public static async Task<int> ClaimIdForAppointmentAsync(int appointmentId)
        {
            await using var context = TestDatabase.CreateDbContext();

            return await context.Set<ClaimLine>()
                .Where(cl => cl.AppointmentId == appointmentId)
                .Select(cl => cl.ClaimId)
                .SingleAsync();
        }

        /// <summary>Gets the claim line ID linked to an appointment.</summary>
        public static async Task<int> ClaimLineIdForAppointmentAsync(int appointmentId)
        {
            await using var context = TestDatabase.CreateDbContext();

            return await context.Set<ClaimLine>()
                .Where(cl => cl.AppointmentId == appointmentId)
                .Select(cl => cl.Id)
                .SingleAsync();
        }

        /// <summary>Gets the current status of a claim.</summary>
        public static async Task<ClaimStatus> ClaimStatusAsync(int claimId)
        {
            await using var context = TestDatabase.CreateDbContext();

            return await context.Set<Claim>()
                .Where(c => c.Id == claimId)
                .Select(c => c.Status)
                .SingleAsync();
        }

        /// <summary>Gets the submitted amount of a claim line.</summary>
        public static async Task<decimal> SubmittedAmountAsync(int claimLineId)
        {
            await using var context = TestDatabase.CreateDbContext();

            return await context.Set<ClaimLine>()
                .Where(cl => cl.Id == claimLineId)
                .Select(cl => cl.SubmittedAmount)
                .SingleAsync();
        }

        /// <summary>Counts the claim lines linked to an appointment.</summary>
        public static async Task<int> CountClaimLinesForAppointmentAsync(int appointmentId)
        {
            await using var context = TestDatabase.CreateDbContext();

            return await context.Set<ClaimLine>()
                .CountAsync(cl => cl.AppointmentId == appointmentId);
        }

        /// <summary>Gets the claim ID belonging to a patient.</summary>
        public static async Task<int> ClaimIdForPatientAsync(string patient)
        {
            await using var context = TestDatabase.CreateDbContext();

            var query =
                from claim in context.Set<Claim>()
                join p in context.Set<Patient>()
                    on claim.PatientId equals p.Id
                join u in context.Set<User>()
                    on p.UserId equals u.Id
                where u.FirstName + " " + u.LastName == patient
                    && claim.Status == ClaimStatus.ToReview
                orderby claim.Id
                select claim.Id;

            return await query.FirstAsync();
        }

        /// <summary>Gets the first claim line ID belonging to a claim.</summary>
        public static async Task<int> ClaimLineIdForClaimAsync(int claimId)
        {
            await using var context = TestDatabase.CreateDbContext();

            return await context.Set<ClaimLine>()
                .Where(cl => cl.ClaimId == claimId)
                .OrderBy(cl => cl.Id)
                .Select(cl => cl.Id)
                .FirstAsync();
        }

        /// <summary>Deletes a claim line to simulate an update request for a missing record.</summary>
        public static async Task DeleteClaimLineAsync(int claimLineId)
        {
            await using var context = TestDatabase.CreateDbContext();

            var claimLine = await context.Set<ClaimLine>()
                .SingleAsync(cl => cl.Id == claimLineId);

            context.Remove(claimLine);
            await context.SaveChangesAsync();
        }
    }
}
