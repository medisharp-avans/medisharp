using Microsoft.EntityFrameworkCore;
using Server.Services.InterFaces;
using Server.Utils;

namespace Server.Data;

public static class MigrationHelper
{
    public const string PatientPolicyNumberPurpose = "Medisharp.Patient.PolicyNumber";
    public const string ClaimPolicyNumberPurpose = "Medisharp.Claim.PolicyNumber";

    public sealed record LegacyPolicyRow(int Id, string? PolicyNumber, string? EncryptedPolicyNumber);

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
                SELECT [Id], [PolicyNumber], [EncryptedPolicyNumber]
                FROM [dbo].[Patients]
                WHERE [PolicyNumber] IS NOT NULL AND LTRIM(RTRIM([PolicyNumber])) <> ''
                """)
            .ToListAsync();

        foreach (var row in rows)
        {
            if (!string.IsNullOrWhiteSpace(row.EncryptedPolicyNumber))
                continue;

            var encrypted = encryptionService.Encrypt(row.PolicyNumber!.Trim(), purpose);

            await context.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE [dbo].[Patients]
                SET [EncryptedPolicyNumber] = {encrypted}
                WHERE [Id] = {row.Id}
                """);
        }
    }
}