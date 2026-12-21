using Microsoft.EntityFrameworkCore;
using Server.Services.InterFaces;
using Server.Utils;

namespace Server.Data;

public static class MigrationHelper
{
    public const string PatientPolicyNumberPurpose = "Medisharp.Patient.PolicyNumber";
    public const string ClaimPolicyNumberPurpose = "Medisharp.Claim.PolicyNumber";

    public sealed record LegacyPolicyRow(int Id, string? PolicyNumber);

    public static async Task BackfillPatientsFromLegacyColumnAsync(
        AppDbContext context,
        IEncryptionService encryptionService,
        string purpose = PatientPolicyNumberPurpose)
    {
        var hasLegacyColumn = await context.Database
            .SqlQueryRaw<int?>(
                "SELECT CASE WHEN COL_LENGTH('dbo.Patients', 'PolicyNumber') IS NULL THEN 0 ELSE 1 END AS [Value]")
            .SingleAsync();

        if (hasLegacyColumn != 1)
            return;

        var rows = await context.Database
            .SqlQueryRaw<LegacyPolicyRow>(
                """
                SELECT [Id], [PolicyNumber]
                FROM [Patients]
                WHERE [PolicyNumber] IS NOT NULL AND LTRIM(RTRIM([PolicyNumber])) <> ''
                """)
            .ToListAsync();

        foreach (var row in rows)
        {
            var patient = await context.Patients.FindAsync(row.Id);
            if (patient is null) continue;

            if (string.IsNullOrWhiteSpace(patient.EncryptedPolicyNumber))
            {
                patient.EncryptedPolicyNumber = encryptionService.Encrypt(
                    row.PolicyNumber!.Trim(),
                    purpose);
            }
        }

        await context.SaveChangesAsync();
    }

    public static async Task BackfillAppointmentsLocalToUtcAsync(
        AppDbContext context,
        CancellationToken cancellationToken = default)
    {
        var appointments = await context.Appointments.ToListAsync(cancellationToken);

        foreach (var appointment in appointments)
        {
            appointment.StartTime = ConvertDateTimeTo.UtcTime(appointment.StartTime);
            appointment.EndTime = ConvertDateTimeTo.UtcTime(appointment.EndTime);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}