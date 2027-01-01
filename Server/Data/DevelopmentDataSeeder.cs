using Server.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

using Server.Data.DevelopmentSeed;

namespace Server.Data;

/// <summary>
/// Creates a large, varied set of fictitious development data on startup and removes it before creating a fresh set.
/// The same data is removed on graceful shutdown. Only runs in Development (see Program.cs).
///
/// The data itself is built by <see cref="DevelopmentSeedBuilder"/> (folder DevelopmentSeed, one part per epic). In short (all fictitious):
///  - Users of every role. The email addresses and the password (<see cref="DevPassword"/>) are fixed: dev-{name}@example.test,
///    for example dev-huisarts, dev-specialist-1, dev-patient-1, dev-medewerker, dev-administratie, dev-systeembeheerder.
///  - 2 GPs, 8 specialists, 60 patients (with and without account, insured and uninsured, one emergency registration)
///  - about 110 referrals (Open, Ingepland, Afgerond; regular, urgent and emergency) with their appointments
///  - several hundred appointments (planned, completed, cancelled, cancelled too late)
///  - 100 claims in every status (ToReview, ReadyToSend, Submitted, Processed, HandledManually) with every insurer outcome
///  - invoices (no insurer, late cancellation, not reimbursed) with reminders and payment plans
///  - notes, prescriptions, research results, allergies, consultation requests, invitations and system notifications
/// </summary>
public sealed class DevelopmentDataSeeder(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<DevelopmentDataSeeder> logger) : IHostedService
{
    // Seed users are recognised by their email address: dev-{name}@example.test
    internal const string UserEmailPrefix = "dev-";
    internal const string UserEmailDomain = "@example.test";
    internal const string TreatmentCodePrefix = "DEV-";
    internal const string InvoiceNumberPrefix = "DEV-";
    // Official RvIG test numbers: https://www.rvig.nl/aansluiting-testen-toetsen-bsn
    internal const string EmmaTestBsn = "999994396";
    internal const string DaanTestBsn = "999994931";
    internal const string NoorTestBsn = "999993653";

    /// <summary>Password of every seeded user, e.g. log in as "dev-huisarts@example.test" (development only).</summary>
    public const string DevPassword = "DevWachtwoord123!";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Also removes leftovers from a previous run that did not shut down cleanly.
        await RemoveSeedDataAsync(db, cancellationToken);

        var encryption = scope.ServiceProvider.GetRequiredService<IEncryptionService>();
        var summary = await new DevelopmentSeedBuilder(db, encryption, configuration).BuildAsync(cancellationToken);
        logger.LogInformation("Development data created: {Summary}", summary);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await RemoveSeedDataAsync(db, cancellationToken);
    }

    /// <summary>
    /// Removes everything that belongs to the seed users, the seed treatment codes and the seed invoices.
    /// The relationships use NoAction, so dependents are deleted first. Data of real (non-seed) users is never touched.
    /// </summary>
    private static async Task RemoveSeedDataAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var userIds = await db.Users
            .Where(u => u.Email.StartsWith(UserEmailPrefix) && u.Email.EndsWith(UserEmailDomain))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        var patientIds = await db.Patients
            .Where(p => (p.UserId.HasValue && userIds.Contains(p.UserId.Value)) ||
                (p.IsTemporaryPatient && p.Email != null && p.Email.StartsWith(UserEmailPrefix) && p.Email.EndsWith(UserEmailDomain)))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var specialistIds = await db.Specialists.Where(s => userIds.Contains(s.UserId)).Select(s => s.Id).ToListAsync(cancellationToken);
        var gpIds = await db.GeneralPractitioners.Where(g => userIds.Contains(g.UserId)).Select(g => g.Id).ToListAsync(cancellationToken);
        var employeeIds = await db.AdministrationEmployee.Where(h => userIds.Contains(h.UserId)).Select(h => h.Id).ToListAsync(cancellationToken);

        var codes = await db.TreatmentCodes
            .Where(t => t.Code.StartsWith(TreatmentCodePrefix))
            .Select(t => t.Code)
            .ToListAsync(cancellationToken);

        var referralIds = await db.Referrals
            .Where(r => patientIds.Contains(r.PatientId) ||
                gpIds.Contains(r.GeneralPractitionerId) ||
                (r.PreferredSpecialistId.HasValue && specialistIds.Contains(r.PreferredSpecialistId.Value)) ||
                codes.Contains(r.TreatmentCode))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        var appointmentIds = await db.Appointments
            .Where(a => patientIds.Contains(a.PatientId) ||
                specialistIds.Contains(a.SpecialistId) ||
                codes.Contains(a.TreatmentCode) ||
                (a.ReferralId.HasValue && referralIds.Contains(a.ReferralId.Value)))
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        var invoiceIds = await db.Invoices
            .Where(i => (i.InvoiceNumber != null && i.InvoiceNumber.StartsWith(InvoiceNumberPrefix)) ||
                i.InvoiceLines.Any(l => appointmentIds.Contains(l.AppointmentId)))
            .Select(i => i.Id)
            .ToListAsync(cancellationToken);

        var claimIds = await db.Claims
            .Where(c => patientIds.Contains(c.PatientId))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        // Batches that a seeded administration employee sent, also those created in the UI, otherwise the employee cannot be deleted.
        var batchIds = await db.ClaimBatches.Where(b => employeeIds.Contains(b.SentById)).Select(b => b.Id).ToListAsync(cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Emails the application sent about seeded appointments and invoices
        await db.EmailMessages
            .Where(e => (e.AppointmentId.HasValue && appointmentIds.Contains(e.AppointmentId.Value)) ||
                (e.InvoiceId.HasValue && invoiceIds.Contains(e.InvoiceId.Value)))
            .ExecuteDeleteAsync(cancellationToken);

        // Invoices
        await db.PaymentReminders.Where(r => invoiceIds.Contains(r.InvoiceId)).ExecuteDeleteAsync(cancellationToken);
        await db.PaymentPlans.Where(p => invoiceIds.Contains(p.InvoiceId)).ExecuteDeleteAsync(cancellationToken);
        await db.InvoiceLines.Where(l => invoiceIds.Contains(l.InvoiceId)).ExecuteDeleteAsync(cancellationToken);
        await db.Invoices.Where(i => invoiceIds.Contains(i.Id)).ExecuteDeleteAsync(cancellationToken);

        // Claims
        await db.ClaimLines.Where(l => claimIds.Contains(l.ClaimId) || appointmentIds.Contains(l.AppointmentId)).ExecuteDeleteAsync(cancellationToken);
        await db.Claims.Where(c => claimIds.Contains(c.Id) || (c.BatchId.HasValue && batchIds.Contains(c.BatchId.Value))).ExecuteDeleteAsync(cancellationToken);
        await db.ClaimBatches.Where(b => batchIds.Contains(b.Id)).ExecuteDeleteAsync(cancellationToken);

        // Clinical data and everything that hangs on appointments, referrals and patients
        await db.Notes.Where(n => appointmentIds.Contains(n.AppointmentId)).ExecuteDeleteAsync(cancellationToken);
        await db.Prescriptions.Where(p => patientIds.Contains(p.PatientId) || specialistIds.Contains(p.SpecialistId)).ExecuteDeleteAsync(cancellationToken);
        var researchResultIds = await db.ResearchResults
            .Where(r => patientIds.Contains(r.PatientId) || userIds.Contains(r.EnteredById))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        await db.Attachments
            .Where(a => userIds.Contains(a.UploadedById) ||
                (a.ReferralId.HasValue && referralIds.Contains(a.ReferralId.Value)) ||
                (a.ResearchResultId.HasValue && researchResultIds.Contains(a.ResearchResultId.Value)))
            .ExecuteDeleteAsync(cancellationToken);
        await db.ResearchResults.Where(r => researchResultIds.Contains(r.Id)).ExecuteDeleteAsync(cancellationToken);
        await db.Allergies.Where(a => patientIds.Contains(a.PatientId) || userIds.Contains(a.AddedById)).ExecuteDeleteAsync(cancellationToken);
        await db.Invitations.Where(i => patientIds.Contains(i.PatientId)).ExecuteDeleteAsync(cancellationToken);
        await db.ConsultationRequests
            .Where(c => patientIds.Contains(c.PatientId) || specialistIds.Contains(c.RequesterId) ||
                (c.RecipientId.HasValue && specialistIds.Contains(c.RecipientId.Value)))
            .ExecuteDeleteAsync(cancellationToken);
        await db.ExternalCalendarEvents.Where(e => specialistIds.Contains(e.SpecialistId)).ExecuteDeleteAsync(cancellationToken);
        await db.SystemNotifications.Where(n => userIds.Contains(n.CreatedById)).ExecuteDeleteAsync(cancellationToken);

        // Planning
        await db.Appointments.Where(a => appointmentIds.Contains(a.Id)).ExecuteDeleteAsync(cancellationToken);
        await db.Referrals.Where(r => referralIds.Contains(r.Id)).ExecuteDeleteAsync(cancellationToken);

        // People and catalogue
        await db.Patients.Where(p => patientIds.Contains(p.Id)).ExecuteDeleteAsync(cancellationToken);
        await db.Specialists.Where(s => specialistIds.Contains(s.Id)).ExecuteDeleteAsync(cancellationToken);
        await db.GeneralPractitioners.Where(g => gpIds.Contains(g.Id)).ExecuteDeleteAsync(cancellationToken);
        await db.AdministrationEmployee.Where(h => employeeIds.Contains(h.Id)).ExecuteDeleteAsync(cancellationToken);
        await DeleteSeedUsersAsync(db, userIds, cancellationToken); // refresh tokens go with their user
        await db.TreatmentCodes.Where(t => codes.Contains(t.Code)).ExecuteDeleteAsync(cancellationToken);

        // Reset identity counters only for tables that are now completely empty,
        // so the seed gets the same ids every run and non-seed records are never affected.
        foreach (var table in IdentityTables)
            await ResetIdentityIfUnusedAsync(db, table, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private static readonly string[] IdentityTables =
    [
        "payment_reminders", "payment_plans", "invoice_lines", "invoices", "claim_lines", "claims", "claim_batches",
        "notes", "prescriptions", "research_results", "allergies", "invitations", "consultation_requests", "system_notifications",
        "administration_employees", "Users", "Patients", "Specialists", "GeneralPractitioners", "Referrals", "Appointments"
    ];


    private static async Task DeleteSeedUsersAsync(AppDbContext db, List<int> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
            return;

        const string trigger = Configurations.Users.UserConfiguration.PreventDeleteTrigger;
        await db.Database.ExecuteSqlRawAsync($"DISABLE TRIGGER [dbo].[{trigger}] ON [dbo].[Users];", cancellationToken);
        await db.Users.Where(u => userIds.Contains(u.Id)).ExecuteDeleteAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync($"ENABLE TRIGGER [dbo].[{trigger}] ON [dbo].[Users];", cancellationToken);
    }

    // EF1002: the interpolated value is always one of the constant table names in this class, never user input,
    // and a table name cannot be passed as a SQL parameter, so ExecuteSqlAsync is not an option here.
#pragma warning disable EF1002
    /// <summary>
    /// Reseeds the identity of an empty table to 0, but only if the identity was used before.
    /// Reseeding a never used identity would make the first id 0 instead of 1.
    /// The table names are constants of this class, so they are safe to put in the SQL.
    /// </summary>
    private static Task<int> ResetIdentityIfUnusedAsync(
        AppDbContext db,
        string tableName,
        CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync($@"
            IF OBJECT_ID('[dbo].[{tableName}]') IS NOT NULL
               AND NOT EXISTS (SELECT 1 FROM [dbo].[{tableName}])
               AND EXISTS (SELECT 1 FROM sys.identity_columns
                           WHERE object_id = OBJECT_ID('[dbo].[{tableName}]') AND last_value IS NOT NULL)
                DBCC CHECKIDENT ('[dbo].[{tableName}]', RESEED, 0) WITH NO_INFOMSGS;",
            cancellationToken);
#pragma warning restore EF1002
}
