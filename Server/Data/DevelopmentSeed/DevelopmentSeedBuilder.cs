using Server.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Text;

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

    /// <summary>
    /// Resolves and normalizes the root directory used to store seeded attachment files on disk.
    /// </summary>
    /// <param name="configuration">
    /// Optional application configuration used to read <c>Attachments:StoragePath</c>.
    /// When <see langword="null"/> or unset, falls back to <c>%LocalApplicationData%/MediSharp/attachments</c>.
    /// </param>
    /// <returns>The normalized full path to the attachment storage root directory.</returns>
    private static string ResolveAttachmentStorageRoot(IConfiguration? configuration) =>
        Path.GetFullPath(
            configuration?["Attachments:StoragePath"]
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MediSharp",
                "attachments"));

    /// <summary>
    /// Builds a minimal, single-page PDF 1.4 document in memory containing a title and a detail line.
    /// Intended for local development seeding without external PDF dependencies.
    /// </summary>
    /// <param name="title">Heading text rendered near the top of the page (16pt Helvetica).</param>
    /// <param name="detail">Secondary text rendered below the title (12pt Helvetica).</param>
    /// <returns>ASCII-encoded byte array representing a minimal PDF file.</returns>
    private static byte[] CreateMinimalPdfBytes(string title, string detail)
    {
        // Escape backslashes and parentheses so literal PDF strings in `Tj` remain valid.
        static string EscapePdfText(string input) =>
            input.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

        // Build a PDF content stream using Helvetica (/F1) and two positioned text lines.
        var streamContent =
            $"BT\n/F1 16 Tf\n50 750 Td\n({EscapePdfText(title)}) Tj\n" +
            $"0 -28 Td\n/F1 12 Tf\n({EscapePdfText(detail)}) Tj\nET\n";

        // Assemble the core PDF 1.4 objects (catalog, pages, letter-sized page, font, and content stream)
        // along with a static cross-reference table and trailer.
        var pdf =
            "%PDF-1.4\n" +
            "1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n" +
            "2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj\n" +
            "3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] " +
            "/Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >> endobj\n" +
            "4 0 obj << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> endobj\n" +
            $"5 0 obj << /Length {Encoding.ASCII.GetByteCount(streamContent)} >>\nstream\n" +
            streamContent +
            "endstream\nendobj\n" +
            "xref\n0 6\n0000000000 65535 f \n" +
            "0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n" +
            "0000000241 00000 n \n" +
            "0000000311 00000 n \n" +
            "trailer << /Size 6 /Root 1 0 R >>\nstartxref\n450\n%%EOF\n";

        return Encoding.ASCII.GetBytes(pdf);
    }
}
