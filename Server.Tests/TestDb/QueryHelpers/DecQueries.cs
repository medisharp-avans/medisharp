
using Microsoft.Data.SqlClient;
using Server.Models.Enums.Claims_and_invoices;

namespace Server.Tests.TestDb.QueryHelpers
{
    /// <summary>Database queries used by the DEC-05 end-to-end tests.</summary>
    public static class DecQueries
    {
        private const string TreatmentCode = "DEC05-001";

        /// <summary>Gets the appointment ID of the DEC-05 test appointment.</summary>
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
            var result = await TestDatabase.QueryAsync(@"
                SELECT c.Id
                FROM Claims c
                JOIN ClaimLines cl ON cl.ClaimId = c.Id
                WHERE cl.AppointmentId = @appointmentId;",
                new SqlParameter("@appointmentId", appointmentId));

            return Convert.ToInt32(result.Rows[0]["Id"]);
        }

        /// <summary>Gets the claim line ID linked to an appointment.</summary>
        public static async Task<int> ClaimLineIdForAppointmentAsync(int appointmentId)
        {
            var result = await TestDatabase.QueryAsync(@"
                SELECT Id
                FROM ClaimLines
                WHERE AppointmentId = @appointmentId;",
                new SqlParameter("@appointmentId", appointmentId));

            return Convert.ToInt32(result.Rows[0]["Id"]);
        }

        /// <summary>Gets the current status of a claim.</summary>
        public static async Task<ClaimStatus> ClaimStatusAsync(int claimId)
        {
            var result = await TestDatabase.QueryAsync(
                "SELECT Status FROM Claims WHERE Id = @id;",
                new SqlParameter("@id", claimId));

            return Enum.Parse<ClaimStatus>(result.Rows[0]["Status"].ToString()!);
        }

        /// <summary>Gets the submitted amount of a claim line.</summary>
        public static async Task<decimal> SubmittedAmountAsync(int claimLineId)
        {
            var result = await TestDatabase.QueryAsync(
                "SELECT SubmittedAmount FROM ClaimLines WHERE Id = @id;",
                new SqlParameter("@id", claimLineId));

            return Convert.ToDecimal(result.Rows[0]["SubmittedAmount"]);
        }

        /// <summary>Counts the claim lines linked to an appointment.</summary>
        public static async Task<int> CountClaimLinesForAppointmentAsync(int appointmentId)
        {
            var result = await TestDatabase.QueryAsync(
                "SELECT COUNT(*) AS Total FROM ClaimLines WHERE AppointmentId = @id;",
                new SqlParameter("@id", appointmentId));

            return Convert.ToInt32(result.Rows[0]["Total"]);
        }


        /// <summary>Gets the claim ID belonging to a patient.</summary>
        public static async Task<int> ClaimIdForPatientAsync(string patient)
        {
            var result = await TestDatabase.QueryAsync(@"
                SELECT TOP (1) c.Id
                FROM Claims c
                JOIN Patients p ON p.Id = c.PatientId
                JOIN Users u ON u.Id = p.UserId
                WHERE CONCAT(u.FirstName, ' ', u.LastName) = @patient
                  AND c.Status = @status
                ORDER BY c.Id;",
                new SqlParameter("@patient", patient),
                new SqlParameter("@status", ClaimStatus.ToReview.ToString()));

            return Convert.ToInt32(result.Rows[0]["Id"]);
        }

        /// <summary>Gets the first claim line ID belonging to a claim.</summary>
        public static async Task<int> ClaimLineIdForClaimAsync(int claimId)
        {
            var result = await TestDatabase.QueryAsync(@"
                SELECT TOP (1) Id
                FROM ClaimLines
                WHERE ClaimId = @claimId
                ORDER BY Id;",
                new SqlParameter("@claimId", claimId));

            return Convert.ToInt32(result.Rows[0]["Id"]);
        }

        /// <summary>Deletes a claim line to simulate an update request for a missing record.</summary>
        public static async Task DeleteClaimLineAsync(int claimLineId)
        {
            await TestDatabase.ExecuteAsync(
                "DELETE FROM ClaimLines WHERE Id = @id;",
                new SqlParameter("@id", claimLineId));
        }

    }
}
