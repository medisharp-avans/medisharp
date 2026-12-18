using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;

namespace Server.Data;

/// <summary>
/// Creates isolated development-only test data on startup and removes it
/// before creating a fresh set. The same data is removed on graceful shutdown.
///
/// Seeded data (all fictitious):
///  - 1 GP (huisarts), 2 specialists (Cardiologie, Dermatologie), 2 patients, 1 hospital employee, 1 system administrator
///  - 3 treatment codes (DEV-CONSULT, DEV-FOLLOWUP, DEV-CHECK)
///  - 2 referrals: #1 already planned (Ingepland, with an appointment), #2 still Open (to plan)
///  - 1 appointment for referral #1 on the next workday at 09:00
///  - 18 research results across the seeded patients for pagination and overview testing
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

        // Also removes leftovers from a previous run that did not shut down cleanly.
        await RemoveSeedDataAsync(db, cancellationToken);
        await SeedAsync(db, cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await RemoveSeedDataAsync(db, cancellationToken);
    }

    private static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        // ----- Users -----
        var gpUser = CreateUser("huisarts", UserRole.Huisarts, "Dr.", "Visser");
        var specialist1User = CreateUser("specialist-1", UserRole.Specialist, "Dr.", "Jansen");
        var specialist2User = CreateUser("specialist-2", UserRole.Specialist, "Dr.", "Bakker");
        var patient1User = CreateUser("patient-1", UserRole.Patient, "Emma", "Testpersoon");
        var patient2User = CreateUser("patient-2", UserRole.Patient, "Daan", "Testpersoon");
        var staffUser = CreateUser("medewerker", UserRole.Ziekenhuismedewerker, "Sanne", "Medewerker");
        var administrationUser = CreateUser("administratie", UserRole.Administratiemedewerker, "Anna", "Administratie");
        var adminUser = CreateUser("systeembeheerder", UserRole.Systeembeheerder, "Bram", "Beheerder");

        db.Users.AddRange(gpUser, specialist1User, specialist2User, patient1User, patient2User, staffUser, administrationUser, adminUser);
        await db.SaveChangesAsync(cancellationToken);

        // ----- General practitioner and specialists -----
        var gp = CreateGeneralPractitioner(gpUser);
        var specialist1 = CreateSpecialist(specialist1User, Specialism.Cardiologie);
        var specialist2 = CreateSpecialist(specialist2User, Specialism.Dermatologie);

        db.GeneralPractitioners.Add(gp);
        db.Specialists.AddRange(specialist1, specialist2);

        // ----- Administration employee who reviews claims -----
        var staff = new AdministrationEmployee { UserId = administrationUser.Id };
        db.AdministrationEmployee.Add(staff);
        await db.SaveChangesAsync(cancellationToken);

        // ----- Patients -----
        var patient1 = new Patient
        {
            UserId = patient1User.Id,
            Bsn = EmmaTestBsn,
            PhoneNumber = "0612345678",
            PostalCode = EmmaTestPostalCode,
            HouseNumber = "1",
            Address = "Teststraat 1",
            City = "Utrecht",
            GeneralPractitionerId = gp.Id,
            HasInsurance = true
        };

        var patient2 = new Patient
        {
            UserId = patient2User.Id,
            Bsn = DaanTestBsn,
            PhoneNumber = "0687654321",
            PostalCode = DaanTestPostalCode,
            HouseNumber = "2",
            Address = "Voorbeeldlaan 2",
            City = "Nieuwegein",
            GeneralPractitionerId = gp.Id,
            HasInsurance = false
        };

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

        await SeedResearchResultsAsync(
            db,
            patient1.Id,
            patient2.Id,
            specialist1User.Id,
            specialist2User.Id,
            cancellationToken);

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
        var processedClaim = CreateClaim(patient1, ClaimStatus.Processed, createdDaysAgo: 9, lastModifiedDaysAgo: 8,
            [CreateReimbursedClaimLine(pastConsult1, consult, reimbursedAmount: 50.00m, submittedDaysAgo: 8)],
            submittedDaysAgo: 8, reviewedBy: staff);

        var readyToSendClaim = CreateClaim(patient1, ClaimStatus.ReadyToSend, createdDaysAgo: 6, lastModifiedDaysAgo: 5,
            [CreateClaimLine(pastCheck, check)], reviewedBy: staff);

        // Two treatment codes on one claim (AC-DEC-01_1): 45 + 75 = 120.
        var toReviewClaimTwoLines = CreateClaim(patient1, ClaimStatus.ToReview, createdDaysAgo: 2, lastModifiedDaysAgo: 2,
            [CreateClaimLine(pastFollowUp2, followUp), CreateClaimLine(pastConsult2, consult)]);

        var toReviewClaimOneLine = CreateClaim(patient1, ClaimStatus.ToReview, createdDaysAgo: 9, lastModifiedDaysAgo: 9,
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

            db.Claims.Add(CreateClaim(patient1, ClaimStatus.ReadyToSend, createdDaysAgo: daysAgo - 1, lastModifiedDaysAgo: daysAgo - 2,
                [CreateClaimLine(appointment, treatment)], reviewedBy: staff));
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedResearchResultsAsync(
        AppDbContext db,
        int patient1Id,
        int patient2Id,
        int specialist1UserId,
        int specialist2UserId,
        CancellationToken cancellationToken)
    {
        var baseReleasedAt = DateTime.UtcNow.AddDays(-20);

        var templates = new[]
        {
            ("Bloedonderzoek", "HbA1c: 41 mmol/mol", "Binnen referentiewaarde voor reguliere controle.", ResearchResultStatus.Definitief),
            ("ECG (hartfilmpje)", "Sinusritme, 68 bpm", "Geen tekenen van acute ischemie.", ResearchResultStatus.Definitief),
            ("Bloedonderzoek", "LDL-cholesterol: 2,4 mmol/L", "Licht verhoogd, leefstijladvies besproken.", ResearchResultStatus.Definitief),
            ("Echocardiografie", "Normale linkerventrikelfunctie", "Geen klepafwijkingen zichtbaar.", ResearchResultStatus.Definitief),
            ("Bloedonderzoek", "Hemoglobine: 8,7 mmol/L", "Normale waarde.", ResearchResultStatus.Definitief),
            ("24-uurs bloeddrukmeting", "Gemiddeld 124/78 mmHg", "Goed ingesteld tijdens dag- en nachtmeting.", ResearchResultStatus.Definitief),
            ("Bloedonderzoek", "TSH: 1,9 mIU/L", "Schildklierfunctie normaal.", ResearchResultStatus.Definitief),
            ("Inspanningstest (ergometrie)", "160 Watt bereikt zonder klachten", "Geen inspanningsgebonden ritmestoornissen.", ResearchResultStatus.Definitief),
            ("Bloedonderzoek", "Creatinine: 76 µmol/L", "Nierfunctie stabiel.", ResearchResultStatus.Definitief),
            ("Röntgenfoto thorax", "Geen infiltraten of stuwing", "Normaal hart- en longbeeld.", ResearchResultStatus.Definitief),
            ("Bloedonderzoek", "Kalium: 4,2 mmol/L", "Binnen normale grenzen.", ResearchResultStatus.Definitief),
            ("Holter-ECG", "Geen relevante pauzes", "Af en toe een extrasystole zonder klachten.", ResearchResultStatus.Definitief),
            ("Bloedonderzoek", "Vitamine D: 68 nmol/L", "Voldoende waarde.", ResearchResultStatus.Definitief),
            ("Bloedonderzoek", "Ferritine: 14 µg/L", "Voorlopige uitslag, overleg gepland.", ResearchResultStatus.Concept)
        };

        var results = new List<ResearchResult>();

        // 14 uitslagen voor patiënt 1 (Emma) -> meer dan 1 pagina bij PageSize = 10
        for (var i = 0; i < templates.Length; i++)
        {
            var (type, value, note, status) = templates[i];
            results.Add(new ResearchResult
            {
                PatientId = patient1Id,
                EnteredById = i % 2 == 0 ? specialist1UserId : specialist2UserId,
                Type = type,
                Value = value,
                Note = note,
                Status = status,
                ReleasedAt = baseReleasedAt.AddHours(i * 6)
            });
        }

        // 4 uitslagen voor patiënt 2 (Daan) -> totaal 18 uitslagen (> 15)
        var patient2Results = new[]
        {
            ("Dermatoscopie", "Rustige pigmentlaesie", "Geen atypische kenmerken bij controle.", ResearchResultStatus.Definitief),
            ("Huidbiopt", "Benigne naevus", "Definitieve pathologie-uitslag ontvangen.", ResearchResultStatus.Definitief),
            ("Allergietest", "Geen reactie op standaardreeks", "Negatieve aflezing na 72 uur.", ResearchResultStatus.Definitief),
            ("Controlefoto huid", "Herstel na behandeling", "Conceptverslag voor vervolgafspraak.", ResearchResultStatus.Concept)
        };

        for (var i = 0; i < patient2Results.Length; i++)
        {
            var (type, value, note, status) = patient2Results[i];
            results.Add(new ResearchResult
            {
                PatientId = patient2Id,
                EnteredById = specialist2UserId,
                Type = type,
                Value = value,
                Note = note,
                Status = status,
                ReleasedAt = baseReleasedAt.AddHours((templates.Length + i) * 6)
            });
        }

        await db.Set<ResearchResult>().AddRangeAsync(results, cancellationToken);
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

        var researchResults = await db.Set<ResearchResult>()
            .Where(r => seededPatientIds.Contains(r.PatientId) || seededUserIds.Contains(r.EnteredById))
            .ToListAsync(cancellationToken);

        var researchResultIds = researchResults
            .Select(r => (int?)r.Id)
            .ToList();

        var attachments = await db.Set<Attachment>()
            .Where(a => a.ResearchResultId.HasValue && researchResultIds.Contains(a.ResearchResultId))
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
        db.Set<Attachment>().RemoveRange(attachments);
        db.Set<ResearchResult>().RemoveRange(researchResults);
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
            { "claim_lines", "claims", "claim_batches", "administration_employees", "Users", "Patients", "Specialists", "GeneralPractitioners", "Referrals", "Appointments", "ResearchResults" })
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
        User user,
        GeneralPractitioner gp,
        string bsn,
        string phoneNumber,
        string address,
        string city,
        bool hasInsurance) => new()
    {
        UserId = user.Id,
        Bsn = bsn,
        PhoneNumber = phoneNumber,
        Address = address,
        City = city,
        GeneralPractitionerId = gp.Id,
        HasInsurance = hasInsurance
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
        PolicyNumber = "DEV-POLIS-0001",
        Status = status,
        CreatedAt = DateTime.UtcNow.AddDays(-createdDaysAgo),
        LastModifiedAt = DateTime.UtcNow.AddDays(-lastModifiedDaysAgo),
        SubmittedAt = submittedDaysAgo.HasValue ? DateTime.UtcNow.AddDays(-submittedDaysAgo.Value) : null,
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