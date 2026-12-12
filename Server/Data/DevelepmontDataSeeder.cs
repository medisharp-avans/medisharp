using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Services.InterFaces;

namespace Server.Data;

/// <summary>
/// Creates isolated development-only test data on startup and removes it
/// before creating a fresh set. The same data is removed on graceful shutdown.
///
/// Seeded data (all fictitious):
///  - 1 GP (huisarts), 2 specialists (Cardiologie, Dermatologie), 2 patients, 1 administration employee
///    (Ziekenhuismedewerker) and 1 administration employee (Administratiemedewerker) who reviews claims
///  - 3 treatment codes (DEV-CONSULT, DEV-FOLLOWUP, DEV-CHECK)
///  - 2 referrals: #1 already planned (Ingepland, with an appointment), #2 still Open (to plan)
///  - 1 appointment for referral #1 on the next workday at 09:00
///  - 5 completed appointments in the past for patient #1, claimed in 4 claims
///    (2x ToReview, 1x ReadyToSend, 1x Processed) for the claims overview (DEC-01)
///  - 24 more completed appointments for patient #1, each in its own ReadyToSend claim (25 ReadyToSend in total),
///    so batches of 10 or more (TC-DEC-01_5, "10 of 25") can be submitted to the (fake) insurer several times
/// </summary>
public sealed class DevelopmentDataSeeder(IServiceScopeFactory scopeFactory) : IHostedService
{
    // Seed users are recognised by their email address: dev-{name}@example.test
    private const string UserEmailPrefix = "dev-";
    private const string UserEmailDomain = "@example.test";
    private const string TreatmentCodePrefix = "DEV-";
    // Official RvIG test numbers: https://www.rvig.nl/aansluiting-testen-toetsen-bsn
    private const string EmmaTestBsn = "999994396";
    private const string DaanTestBsn = "999994931";
    private const string EmmaTestPostalCode = "1230 OO";
    private const string DaanTestPostalCode = "1240 II";

    /// <summary>Password of every seeded user, e.g. log in as "dev-seed-huisarts" (development only).</summary>
    public const string DevPassword = "DevWachtwoord123!";

    private static readonly PasswordHasher<User> PasswordHasher = new();

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var encryptionService = scope.ServiceProvider.GetRequiredService<IEncryptionService>();

        if (await HasSubmittedReferralsAsync(db, cancellationToken))
        {
            await UpdatePreservedDemoPatientsAsync(db, cancellationToken);
            await EnsureAdministrationEmployeeAsync(db, cancellationToken);
            return;
        }

        // Also removes leftovers from a previous run that did not shut down cleanly.
        await RemoveSeedDataAsync(db, cancellationToken);
        await SeedAsync(db, encryptionService, cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (!await HasSubmittedReferralsAsync(db, cancellationToken))
            await RemoveSeedDataAsync(db, cancellationToken);
    }

    // Keep demo accounts and patients once a manually submitted referral depends on them.
    private static Task<bool> HasSubmittedReferralsAsync(AppDbContext db, CancellationToken cancellationToken) =>
        db.Referrals.AnyAsync(referral => referral.MedicalInformation != null &&
            (referral.GeneralPractitioner.User.Email.StartsWith(UserEmailPrefix) ||
             (referral.Patient.User != null && referral.Patient.User.Email.StartsWith(UserEmailPrefix))), cancellationToken);

    // Update only the original demo records, in place, so their IDs and referrals remain linked.
    private static async Task UpdatePreservedDemoPatientsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var updates = new[]
        {
            (Email: "dev-patient-1@example.test", OldBsn: "000000001", Bsn: EmmaTestBsn, PostalCode: EmmaTestPostalCode, HouseNumber: "1"),
            (Email: "dev-patient-2@example.test", OldBsn: "000000002", Bsn: DaanTestBsn, PostalCode: DaanTestPostalCode, HouseNumber: "2")
        };
        foreach (var (email, oldBsn, bsn, postalCode, houseNumber) in updates)
        {
            var patient = await db.Patients.SingleOrDefaultAsync(p => p.User != null &&
                p.User.Email == email && (p.Bsn == oldBsn || p.Bsn == bsn), cancellationToken);
            if (patient is null) continue;

            if (patient.Bsn == oldBsn &&
                !await db.Patients.AnyAsync(p => p.Bsn == bsn, cancellationToken))
                patient.Bsn = bsn;
            patient.PostalCode ??= postalCode;
            patient.HouseNumber ??= houseNumber;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    // The administration account was added after some local databases were already preserved;
    // create it there too, so the claims overview (DEC-01) can be used without a reset.
    private static async Task EnsureAdministrationEmployeeAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var email = $"{UserEmailPrefix}administratie{UserEmailDomain}";
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (user is null)
        {
            user = CreateUser("administratie", UserRole.Administratiemedewerker, "Anna", "Administratie");
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.AdministrationEmployee.AnyAsync(e => e.UserId == user.Id, cancellationToken))
        {
            db.AdministrationEmployee.Add(new AdministrationEmployee { UserId = user.Id });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task SeedAsync(AppDbContext db, IEncryptionService encryptionService, CancellationToken cancellationToken)
    {
        // ----- Users -----
        var gpUser = CreateUser("huisarts", UserRole.Huisarts, "Dr.", "Visser");
        var specialist1User = CreateUser("specialist-1", UserRole.Specialist, "Dr.", "Jansen");
        var specialist2User = CreateUser("specialist-2", UserRole.Specialist, "Dr.", "Bakker");
        var patient1User = CreateUser("patient-1", UserRole.Patient, "Emma", "Testpersoon");
        var patient2User = CreateUser("patient-2", UserRole.Patient, "Daan", "Testpersoon");
        var staffUser = CreateUser("medewerker", UserRole.Ziekenhuismedewerker, "Sanne", "Medewerker");
        var adminUser = CreateUser("administratie", UserRole.Administratiemedewerker, "Mila", "Administratie");
        var systemAdminUser = CreateUser("systeembeheerder", UserRole.Systeembeheerder, "Sam", "Beheerder");

        db.Users.AddRange(gpUser, specialist1User, specialist2User, patient1User, patient2User, staffUser, adminUser, systemAdminUser);

        await db.SaveChangesAsync(cancellationToken);

        // ----- General practitioner and specialists -----
        var gp = CreateGeneralPractitioner(gpUser);
        var specialist1 = CreateSpecialist(specialist1User, Specialism.Cardiologie);
        var specialist2 = CreateSpecialist(specialist2User, Specialism.Dermatologie);

        db.GeneralPractitioners.Add(gp);
        db.Specialists.AddRange(specialist1, specialist2);

        // ----- Administration employees -----
        var staff = new AdministrationEmployee
        {
            UserId = staffUser.Id,
        };

        var admin = new AdministrationEmployee
        {
            UserId = adminUser.Id,
        };

        db.AdministrationEmployee.AddRange(staff, admin);
        await db.SaveChangesAsync(cancellationToken);

        // ----- Patients (only patient #1 is insured) -----
        var patient1 = CreatePatient(
            encryptionService,
            patient1User, gp, "000000001", "0612345678",
            "Teststraat 1", "Utrecht",
            hasInsurance: true,
            policyNumber: "DEV-PATIENT-0001");

        var patient2 = CreatePatient(
            encryptionService,
            patient2User, gp, "000000002", "0687654321",
            "Voorbeeldlaan 2", "Nieuwegein",
            hasInsurance: true,
            policyNumber: "DEV-PATIENT-0001");

        db.Patients.AddRange(patient1, patient2);

        // ----- Treatment codes -----
        var consult = CreateTreatmentCode("CONSULT", "Standaard eerste consult (ontwikkeldata)", Specialism.Cardiologie, durationInQuarters: 4, cost: 75.00m);
        var followUp = CreateTreatmentCode("FOLLOWUP", "Vervolgconsult (ontwikkeldata)", Specialism.Cardiologie, durationInQuarters: 2, cost: 45.00m);
        var check = CreateTreatmentCode("CHECK", "Controleafspraak (ontwikkeldata)", Specialism.KNO, durationInQuarters: 2, cost: 35.00m);

        db.TreatmentCodes.AddRange(consult, followUp, check);
        await db.SaveChangesAsync(cancellationToken);

        // ----- Referrals: #1 is already planned, #2 is still open so it can be planned in the UI -----
        var referral1 = CreateReferral(patient1, gp, specialist1, consult, "Ingepland", daysAgo: 2,
            "Testverwijzing wegens aanhoudende klachten.", "Ontwikkeldata: klachten bestaan enkele weken.");
        var referral2 = CreateReferral(patient2, gp, specialist2, check, "Open", daysAgo: 1,
            "Testverwijzing voor een controle.", "Ontwikkeldata: periodieke controle.");

        db.Referrals.AddRange(referral1, referral2);
        await db.SaveChangesAsync(cancellationToken);

        // ----- Planned appointment for referral #1 on the next workday at 09:00 -----
        db.Appointments.Add(CreateAppointment(patient1, specialist1, consult, NextWorkday(1).AddHours(9),
            AppointmentStatus.Ingepland, referral1));

        await db.SaveChangesAsync(cancellationToken);

        
        // ----- Completed appointments in the past for patient #1 -----
        // Each claim line needs its own appointment, because an appointment is claimed at most once.
        // Each appointment also gets its own referral: the treatment code (and so the price sent to the insurer)
        // comes from the referral, and a claim with a treatment without a code cannot be submitted.
        var today = DateTime.UtcNow.Date;
        var pastConsult1 = await CreateCompletedAppointmentAsync(db, patient1, gp, specialist1, consult, today.AddDays(-10).AddHours(9), cancellationToken);
        var pastFollowUp1 = await CreateCompletedAppointmentAsync(db, patient1, gp, specialist1, followUp, today.AddDays(-10).AddHours(11), cancellationToken);
        var pastCheck = await CreateCompletedAppointmentAsync(db, patient1, gp, specialist1, check, today.AddDays(-7).AddHours(9), cancellationToken);
        var pastFollowUp2 = await CreateCompletedAppointmentAsync(db, patient1, gp, specialist1, followUp, today.AddDays(-4).AddHours(9), cancellationToken);
        var pastConsult2 = await CreateCompletedAppointmentAsync(db, patient1, gp, specialist1, consult, today.AddDays(-2).AddHours(9), cancellationToken);

        db.Appointments.AddRange(pastConsult1, pastFollowUp1, pastCheck, pastFollowUp2, pastConsult2);
        await db.SaveChangesAsync(cancellationToken);

        // ----- Claims for the claims overview (DEC-01): 1x Processed, 1x ReadyToSend, 2x ToReview -----
        var processedClaim = CreateClaim(encryptionService, patient1, ClaimStatus.Processed, createdDaysAgo: 9, lastModifiedDaysAgo: 8,
            [CreateReimbursedClaimLine(pastConsult1, consult, reimbursedAmount: 50.00m, submittedDaysAgo: 8)],
            submittedDaysAgo: 8, reviewedBy: staff);

        var readyToSendClaim = CreateClaim(encryptionService, patient1, ClaimStatus.ReadyToSend, createdDaysAgo: 6, lastModifiedDaysAgo: 5,
            [CreateClaimLine(pastCheck, check)], reviewedBy: staff);

        // Two treatment codes on one claim (AC-DEC-01_1): 45 + 75 = 120.
        var toReviewClaimTwoLines = CreateClaim(
            encryptionService,
            patient1,
            ClaimStatus.ToReview,
            createdDaysAgo: 2,
            lastModifiedDaysAgo: 2,
            [CreateClaimLine(pastFollowUp2, followUp), CreateClaimLine(pastConsult2, consult)]);

        var toReviewClaimOneLine = CreateClaim(
            encryptionService,
            patient1,
            ClaimStatus.ReadyToSend,
            createdDaysAgo: 9,
            lastModifiedDaysAgo: 9,
            [CreateClaimLine(pastFollowUp1, followUp)]);

        db.Claims.AddRange(processedClaim, readyToSendClaim, toReviewClaimTwoLines, toReviewClaimOneLine);
        await db.SaveChangesAsync(cancellationToken);

        // ----- Extra ReadyToSend claims, so batches can be submitted several times while testing -----
        const int extraReadyToSendClaims = 24;
        TreatmentCode[] treatments = [consult, followUp, check];
        for (var i = 0; i < extraReadyToSendClaims; i++)
        {
            var treatment = treatments[i % treatments.Length];
            var daysAgo = 12 + (i * 2);
            var appointment = await CreateCompletedAppointmentAsync(db, patient1, gp, specialist1, treatment,
                today.AddDays(-daysAgo).AddHours(10), cancellationToken);
            db.Appointments.Add(appointment);
            await db.SaveChangesAsync(cancellationToken);

            db.Claims.Add(CreateClaim(encryptionService, patient1, ClaimStatus.ReadyToSend, createdDaysAgo: daysAgo - 1, lastModifiedDaysAgo: daysAgo - 2,
                [CreateClaimLine(appointment, treatment)], reviewedBy: staff));
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task RemoveSeedDataAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var seededUserIds = await db.Users
            .Where(u => u.Email.StartsWith(UserEmailPrefix) && u.Email.EndsWith(UserEmailDomain))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        var seededPatientIds = await db.Patients
            .Where(p => p.UserId.HasValue && seededUserIds.Contains(p.UserId.Value))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var seededSpecialistIds = await db.Specialists
            .Where(s => seededUserIds.Contains(s.UserId))
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var seededGpIds = await db.GeneralPractitioners
            .Where(g => seededUserIds.Contains(g.UserId))
            .Select(g => g.Id)
            .ToListAsync(cancellationToken);

        var seededTreatmentCodes = await db.TreatmentCodes
            .Where(t => t.Code.StartsWith(TreatmentCodePrefix))
            .Select(t => t.Code)
            .ToListAsync(cancellationToken);

        var seededReferralIds = await db.Referrals
            .Where(r =>
                seededPatientIds.Contains(r.PatientId) ||
                seededGpIds.Contains(r.GeneralPractitionerId) ||
                (r.PreferredSpecialistId.HasValue &&
                 seededSpecialistIds.Contains(r.PreferredSpecialistId.Value)) ||
                seededTreatmentCodes.Contains(r.TreatmentCode))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        var claims = await db.Claims
            .Include(c => c.ClaimLines)
            .Where(c => seededPatientIds.Contains(c.PatientId))
            .ToListAsync(cancellationToken);

        var appointments = await db.Appointments
            .Where(a =>
                seededPatientIds.Contains(a.PatientId) ||
                seededSpecialistIds.Contains(a.SpecialistId) ||
                (a.ReferralId.HasValue && seededReferralIds.Contains(a.ReferralId.Value)))
            .ToListAsync(cancellationToken);

        var referrals = await db.Referrals
            .Where(r => seededReferralIds.Contains(r.Id))
            .ToListAsync(cancellationToken);

        var patients = await db.Patients
            .Where(p => seededPatientIds.Contains(p.Id))
            .ToListAsync(cancellationToken);

        var specialists = await db.Specialists
            .Where(s => seededSpecialistIds.Contains(s.Id))
            .ToListAsync(cancellationToken);

        var generalPractitioners = await db.GeneralPractitioners
            .Where(g => seededGpIds.Contains(g.Id))
            .ToListAsync(cancellationToken);

        var administrationEmployees = await db.AdministrationEmployee
            .Where(h => seededUserIds.Contains(h.UserId))
            .ToListAsync(cancellationToken);

        // Batches that a seeded administration employee submitted in the UI, otherwise the employee cannot be deleted.
        var administrationEmployeeIds = administrationEmployees.Select(h => h.Id).ToList();
        var claimBatches = await db.ClaimBatches
            .Where(b => administrationEmployeeIds.Contains(b.SentById))
            .ToListAsync(cancellationToken);

        var users = await db.Users
            .Where(u => seededUserIds.Contains(u.Id))
            .ToListAsync(cancellationToken);

        var treatmentCodes = await db.TreatmentCodes
            .Where(t => seededTreatmentCodes.Contains(t.Code))
            .ToListAsync(cancellationToken);

        // Delete dependents first because the relationships use NoAction.
        db.ClaimLines.RemoveRange(claims.SelectMany(c => c.ClaimLines));
        db.Claims.RemoveRange(claims);
        db.ClaimBatches.RemoveRange(claimBatches);
        db.Appointments.RemoveRange(appointments);
        db.Referrals.RemoveRange(referrals);
        db.Patients.RemoveRange(patients);
        db.Specialists.RemoveRange(specialists);
        db.GeneralPractitioners.RemoveRange(generalPractitioners);
        db.AdministrationEmployee.RemoveRange(administrationEmployees);
        db.Users.RemoveRange(users);
        db.TreatmentCodes.RemoveRange(treatmentCodes);

        await db.SaveChangesAsync(cancellationToken);

        // Reset identity counters only for tables that are now completely empty,
        // so the seed gets the same ids every run and non-seed records are never affected.
        foreach (var table in new[]
                 { "claim_lines", "claims", "claim_batches", "administration_employees", "Users", "Patients", "Specialists", "GeneralPractitioners", "Referrals", "Appointments" })
        {
            await ResetIdentityIfUnusedAsync(db, table, cancellationToken);
        }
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
            IF NOT EXISTS (SELECT 1 FROM [dbo].[{tableName}])
               AND EXISTS (SELECT 1 FROM sys.identity_columns
                           WHERE object_id = OBJECT_ID('[dbo].[{tableName}]') AND last_value IS NOT NULL)
                DBCC CHECKIDENT ('[dbo].[{tableName}]', RESEED, 0) WITH NO_INFOMSGS;",
            cancellationToken);
#pragma warning restore EF1002

    // ===== Helpers to create the seed entities =====

    private static User CreateUser(string name, UserRole role, string firstName, string lastName) => new()
    {
        FirstName = firstName,
        LastName = lastName,
        Email = $"{UserEmailPrefix}{name}{UserEmailDomain}",
        PasswordHash = PasswordHasher.HashPassword(null!, DevPassword),
        Role = role,
        IsActive = true
    };

    private static GeneralPractitioner CreateGeneralPractitioner(User user) => new()
    {
        UserId = user.Id
    };

    private static Specialist CreateSpecialist(User user, Specialism specialism) => new()
    {
        UserId = user.Id,
        Specialism = specialism
    };

    private static Patient CreatePatient(
        IEncryptionService encryptionService,
        User user,
        GeneralPractitioner gp,
        string bsn,
        string phoneNumber,
        string address,
        string city,
        bool hasInsurance,
        string? policyNumber = null) => new()
    {
        UserId = user.Id,
        Bsn = bsn,
        PhoneNumber = phoneNumber,
        Address = address,
        City = city,
        GeneralPractitionerId = gp.Id,
        HasInsurance = hasInsurance,
        EncryptedPolicyNumber = string.IsNullOrWhiteSpace(policyNumber)
        ? null
        : encryptionService.Encrypt(policyNumber, "PatientPolicyNumbers")
    };

    /// <summary>The code gets the DEV- prefix, so it is removed again with the rest of the seed data.</summary>
    private static TreatmentCode CreateTreatmentCode(
        string name,
        string description,
        Specialism specialism,
        int durationInQuarters,
        decimal cost) => new()
    {
        Code = $"{TreatmentCodePrefix}{name}",
        Description = description,
        Specialism = specialism,
        DurationInQuarters = durationInQuarters,
        Cost = cost,
        IsActive = true
    };

    /// <summary>A regular referral to the preferred specialist, for that specialist's specialism.</summary>
    private static Referral CreateReferral(
        Patient patient,
        GeneralPractitioner gp,
        Specialist preferredSpecialist,
        TreatmentCode treatmentCode,
        string status,
        int daysAgo,
        string reason,
        string questionnaire) => new()
    {
        PatientId = patient.Id,
        GeneralPractitionerId = gp.Id,
        Specialism = preferredSpecialist.Specialism,
        PreferredSpecialistId = preferredSpecialist.Id,
        Reason = reason,
        Questionnaire = questionnaire,
        Urgency = ReferralUrgency.Regulier,
        TreatmentCode = treatmentCode.Code,
        Status = status,
        CreatedAt = DateTime.UtcNow.AddDays(-daysAgo)
    };

    /// <summary>
    /// A completed appointment in the past with its own referral (status "Afgerond"), saved so the appointment
    /// can point to it. The referral was written two weeks before the appointment.
    /// </summary>
    private static async Task<Appointment> CreateCompletedAppointmentAsync(
        AppDbContext db,
        Patient patient,
        GeneralPractitioner gp,
        Specialist specialist,
        TreatmentCode treatmentCode,
        DateTime startTime,
        CancellationToken cancellationToken)
    {
        var referral = CreateReferral(patient, gp, specialist, treatmentCode, "Afgerond",
            daysAgo: (DateTime.UtcNow.Date - startTime.Date).Days + 14,
            "Testverwijzing voor een afgeronde behandeling.", "Ontwikkeldata: afgeronde behandeling.");
        db.Referrals.Add(referral);
        await db.SaveChangesAsync(cancellationToken);

        return CreateAppointment(patient, specialist, treatmentCode, startTime, AppointmentStatus.Voltooid, referral);
    }

    /// <summary>The end time follows from the duration of the treatment code (in quarters of an hour).</summary>
    private static Appointment CreateAppointment(
        Patient patient,
        Specialist specialist,
        TreatmentCode treatmentCode,
        DateTime startTime,
        AppointmentStatus status,
        Referral? referral = null) => new()
    {
        PatientId = patient.Id,
        SpecialistId = specialist.Id,
        ReferralId = referral?.Id,
        StartTime = startTime,
        EndTime = startTime.AddMinutes(treatmentCode.DurationInQuarters * 15),
        Status = status
    };

    private static Claim CreateClaim(
        IEncryptionService encryptionService,
        Patient patient,
        ClaimStatus status,
        int createdDaysAgo,
        int lastModifiedDaysAgo,
        List<ClaimLine> claimLines,
        int? submittedDaysAgo = null,
        AdministrationEmployee? reviewedBy = null) => new()
    {
        PatientId = patient.Id,
        ReviewedById = reviewedBy?.Id,
        EncryptedPolicyNumber = encryptionService.Encrypt(
        "DEV-POLIS-0001",
        "ClaimPolicyNumbers"),
        Status = status,
        CreatedAt = DateTime.UtcNow.AddDays(-createdDaysAgo),
        LastModifiedAt = DateTime.UtcNow.AddDays(-lastModifiedDaysAgo),
        SubmittedAt = submittedDaysAgo.HasValue
        ? DateTime.UtcNow.AddDays(-submittedDaysAgo.Value)
        : null,
        ClaimLines = claimLines
    };

    /// <summary>A claim line that has not been submitted yet, for the full cost of the treatment code.</summary>
    private static ClaimLine CreateClaimLine(Appointment appointment, TreatmentCode treatmentCode) => new()
    {
        AppointmentId = appointment.Id,
        SubmittedAmount = treatmentCode.Cost
    };

    /// <summary>A claim line that was submitted once and partially reimbursed by the insurer.</summary>
    private static ClaimLine CreateReimbursedClaimLine(
        Appointment appointment,
        TreatmentCode treatmentCode,
        decimal reimbursedAmount,
        int submittedDaysAgo) => new()
    {
        AppointmentId = appointment.Id,
        SubmittedAmount = treatmentCode.Cost,
        ReimbursedAmount = reimbursedAmount,
        Status = ClaimLineStatus.PartiallyReimbursed,
        SubmittedAt = DateTime.UtcNow.AddDays(-submittedDaysAgo),
        SubmissionCount = 1
    };

    /// <summary>The date (00:00) of the n-th workday from today, skipping Saturdays and Sundays.</summary>
    private static DateTime NextWorkday(int workdaysAhead)
    {
        var date = DateTime.UtcNow.Date;
        while (workdaysAhead > 0)
        {
            date = date.AddDays(1);
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                workdaysAhead--;
        }
        return date;
    }
}
