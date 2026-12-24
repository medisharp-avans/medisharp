using Server.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Server.Data.DevelopmentSeed;

/// <summary>
/// Builds the development data in memory (one partial file per epic, in a folder named after the epic like the models)
/// and stores it with a single SaveChanges, so a failure leaves no half-filled database.
/// The random numbers use a fixed seed, so every run creates the same shape of data (dates are relative to now).
/// Entities are linked with navigation properties instead of ids, so no step has to wait for the database.
/// </summary>
internal sealed partial class DevelopmentSeedBuilder(AppDbContext db, IEncryptionService encryption)
{
    private static readonly string PasswordHash = new PasswordHasher<User>().HashPassword(null!, DevelopmentDataSeeder.DevPassword);

    private readonly Random _random = new(20261222);
    private readonly DateTime _now = DateTime.UtcNow;
    private DateTime Today => _now.Date;
    private const string PatientPolicyNumberPurpose = "PatientPolicyNumbers";
    private const string ClaimPolicyNumberPurpose = "ClaimPolicyNumbers";

    private readonly List<GeneralPractitioner> _gps = [];
    private readonly List<Specialist> _specialists = [];
    private readonly List<AdministrationEmployee> _employees = [];
    private readonly List<Patient> _patients = [];
    // The policy numbers as typed; the patients and claims only store them encrypted.
    private readonly Dictionary<Patient, string> _policyNumbers = [];
    private readonly Dictionary<string, TreatmentCode> _codes = [];
    private readonly Dictionary<Specialism, Specialist> _specialistBySpecialism = [];
    private readonly HashSet<string> _usedBsns = [DevelopmentDataSeeder.EmmaTestBsn, DevelopmentDataSeeder.DaanTestBsn, DevelopmentDataSeeder.NoorTestBsn];
    private readonly List<Appointment> _appointments = [];
    private readonly Dictionary<Specialist, List<(DateTime Start, DateTime End)>> _busy = [];
    private User _adminUser = null!;
    private User _hospitalStaffUser = null!;
    private List<Medication> _medications = [];

    /// <summary>Creates all data, stores it and returns a one-line summary for the log.</summary>
    public async Task<string> BuildAsync(CancellationToken cancellationToken)
    {
        _medications = await db.Medications.ToListAsync(cancellationToken);

        // One part per epic, in the same folders as the models (Users, GeneralPractitionerPortal, Appointments, ...).
        AddPeople();
        AddTreatmentCodes();
        AddReferralsAndAppointments();
        AddNotes();
        AddClaims();
        AddInvoices();
        AddPrescriptions();
        AddConsultationRequests();
        AddResearchResults();
        AddAllergies();
        AddInvitations();
        AddSystemNotifications();

        var summary = string.Join(", ", db.ChangeTracker.Entries()
            .GroupBy(e => e.Metadata.ClrType.Name)
            .OrderByDescending(g => g.Count())
            .Select(g => $"{g.Count()} {g.Key}"));

        await db.SaveChangesAsync(cancellationToken);
        return summary;
    }

    private static T Pick<T>(IReadOnlyList<T> items, int index) => items[index % items.Count];

    private void Shuffle<T>(List<T> items)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
