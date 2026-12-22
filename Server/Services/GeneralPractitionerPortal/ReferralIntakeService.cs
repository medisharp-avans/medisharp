using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Server.Exceptions;
using Server.Extensions;
using Server.Repositories.Interfaces;
using Server.Services.Interfaces;

namespace Server.Services.GeneralPractitionerPortal;

/// <summary>Validates referrals, stages attachments, plans the first appointment and loads data for the referral form.</summary>
public class ReferralIntakeService(IReferralRepository repository, ITreatmentCodeRepository treatments,
    IAppointmentService appointments, IPlanningRepository planningRepository, IConfiguration configuration)
    : IReferralIntakeService
{
    private const long PerFileLimit = 10 * 1024 * 1024;
    private const long TotalLimit = 25 * 1024 * 1024;
    private const string NoKnownAllergies = "Geen bekende allergieën";

    /// <inheritdoc />
    public Task<CreateReferralResult> CreateAsync(CreateReferralIntakeDTO request, int userId,
        CancellationToken cancellationToken = default) =>
        CreateWithAttachmentsAsync(request, userId, [], cancellationToken);

    /// <inheritdoc />
    public async Task<CreateReferralResult> CreateWithAttachmentsAsync(CreateReferralIntakeDTO request,
        int userId, IReadOnlyList<IFormFile> files, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var validationResults = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), validationResults, true))
        {
            return new CreateReferralResult
            {
                Errors = validationResults
                    .SelectMany(result => result.MemberNames.Select(member => new
                    {
                        Field = JsonNamingPolicy.CamelCase.ConvertName(member),
                        Message = result.ErrorMessage!
                    }))
                    .GroupBy(error => error.Field)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.Message).ToArray())
            };
        }

        var treatment = await treatments.FindByCodeAsync(request.TreatmentCode!.Trim().ToUpperInvariant(),
            cancellationToken);
        if (treatment is null)
            return Invalid("treatmentCode", "Kies een geldige behandelcode");
        if (!string.Equals(treatment.Specialism.ToString(), request.Specialism!.Trim(), StringComparison.OrdinalIgnoreCase))
            return Invalid("treatmentCode", "De behandelcode hoort niet bij het gekozen specialisme");

        var gpId = await repository.FindGeneralPractitionerIdAsync(userId, cancellationToken);
        if (gpId is null) return new CreateReferralResult { MissingGeneralPractitioner = true };

        if (request.PreferredSpecialistId is int preferredSpecialistId &&
            !await repository.IsSpecialistInSpecialismAsync(preferredSpecialistId, treatment.Specialism, cancellationToken))
        {
            return Invalid("preferredSpecialistId", "Kies een specialist van het gekozen specialisme");
        }

        var postalCode = request.PatientPostalCode!.Trim();
        var patient = new Patient
        {
            Bsn = request.Bsn!,
            FirstName = request.PatientFirstName!.Trim(),
            NamePrefix = Optional(request.PatientNamePrefix),
            LastName = request.PatientLastName!.Trim(),
            PostalCode = $"{postalCode[..4]}{postalCode[^2..].ToUpperInvariant()}",
            HouseNumber = request.PatientHouseNumber!.Trim(),
            PhoneNumber = Optional(request.PatientPhoneNumber),
            Email = request.PatientEmailAddress!.Trim(),
            GeneralPractitionerId = gpId,
            IsTemporaryPatient = true
        };
        var referral = new Referral
        {
            GeneralPractitionerId = gpId.Value,
            Specialism = treatment.Specialism,
            PreferredSpecialistId = request.PreferredSpecialistId,
            TreatmentCode = treatment.Code,
            Reason = request.ReasonForReferral!,
            ClinicalQuestion = Optional(request.ClinicalQuestion),
            Medication = request.Medication!,
            MedicalInformation = request.MedicalInformation!,
            Urgency = request.Urgency!.Value
        };

        var allergy = request.Allergies!.Trim();
        if (allergy != NoKnownAllergies)
        {
            if (!Enum.GetNames<Allergen>().Contains(allergy))
                return Invalid("allergies", "Kies een allergie uit de lijst");
            patient.Allergies.Add(new Allergy { Description = Enum.Parse<Allergen>(allergy), AddedById = userId });
        }

        if (await repository.IsEmailOfOtherPatientAsync(patient.Email, patient.Bsn, cancellationToken))
            return Invalid("patientEmailAddress", "Dit e-mailadres hoort al bij een andere patiënt");

        if (files.Count > 5 || files.Any(file => file.Length <= 0 || file.Length > PerFileLimit) ||
            files.Sum(file => file.Length) > TotalLimit) return InvalidAttachments();

        // Each request owns this randomly named directory outside the web root.
        var directoryKey = Guid.NewGuid().ToString("N");
        var root = Path.GetFullPath(configuration["Attachments:StoragePath"] ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MediSharp", "attachments"));
        var directory = Path.Combine(root, directoryKey);
        var committed = false;
        try
        {
            foreach (var file in files)
            {
                var attachment = await StageAttachmentAsync(file, directory, directoryKey, cancellationToken);
                if (attachment is null) return InvalidAttachments();
                attachment.UploadedById = userId;
                referral.Attachments.Add(attachment);
            }

            await repository.AddIntakeAsync(patient, referral, cancellationToken);
            committed = true;

            // AFS-06: the system plans the appointment itself. If planning is impossible, the referral stays open.
            // The GP only gets the status back, not when the hospital appointment is (data minimisation).
            if (configuration.IsFeatureEnabled(Feature.AppointmentAutoScheduling))
                await appointments.ScheduleReferralAsync(referral, cancellationToken);
            return new CreateReferralResult
            {
                Referral = new CreatedReferralDTO(referral.Id, referral.Status.ToString(),
                    DateTime.SpecifyKind(referral.CreatedAt, DateTimeKind.Utc))
            };
        }
        catch (PatientDetailsMismatchException)
        {
            return new CreateReferralResult { PatientDetailsMismatch = true };
        }
        finally
        {
            if (!committed && Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    /// <inheritdoc />
    public Task<ReferralPatientSearchDTO> FindPatientsByNameAsync(string query, int userId, CancellationToken cancellationToken) =>
        repository.FindPatientsByNameAsync(
            string.Join(' ', query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), userId, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReferralListItemDTO>> GetOpenReferralsAsync(
        int page, int? ownerUserId, CancellationToken cancellationToken)
    {
        var referrals = await repository.GetOpenPageAsync(page, ownerUserId, cancellationToken);
        return configuration.IsFeatureEnabled(Feature.AppointmentAutoScheduling)
            ? referrals
            : referrals.Select(referral => referral with { SchedulingIssue = null }).ToList();
    }

    /// <inheritdoc />
    public Task<ReferralOptionsDTO> GetOptionsAsync(CancellationToken cancellationToken) =>
        repository.GetOptionsAsync(cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<SpecialistOptionDTO>> GetSpecialistOptionsAsync(
        Specialism specialism, CancellationToken cancellationToken) =>
        planningRepository.GetSpecialistOptionsAsync(specialism, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetSpecialismsAsync(CancellationToken cancellationToken) =>
        treatments.GetSpecialismsAsync(cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<TreatmentCodeDTO>> GetTreatmentsAsync(string specialism,
        CancellationToken cancellationToken) => treatments.GetBySpecialismAsync(specialism.Trim(), cancellationToken);

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CreateReferralResult Invalid(string field, string message) =>
        new() { Errors = new() { [field] = [message] } };

    private static CreateReferralResult InvalidAttachments() => Invalid("attachments",
        "Kies maximaal 5 PDF-, JPG- of PNG-bestanden van maximaal 10 MB per bestand en 25 MB samen.");

    // Keep file contents out of the web root and never use the supplied name as a path.
    private static async Task<Attachment?> StageAttachmentAsync(IFormFile file, string directory, string directoryKey,
        CancellationToken cancellationToken)
    {
        var name = file.FileName;
        if (name.Length > 255 || name != Path.GetFileName(name) ||
            name.IndexOfAny(['/', '\\', ':']) >= 0 || name.Any(char.IsControl)) return null;

        var data = new byte[checked((int)file.Length)];
        await using var source = file.OpenReadStream();
        try { await source.ReadExactlyAsync(data, cancellationToken); }
        catch (EndOfStreamException) { return null; }
        if (source.ReadByte() != -1) return null;

        var contentType = DetectType(data, Path.GetExtension(name).ToLowerInvariant());
        if (contentType is null) return null;

        Directory.CreateDirectory(directory);
        var key = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(Path.Combine(directory, key), data, cancellationToken);
        return new Attachment
        {
            FileName = name,
            ContentType = contentType,
            StorageKey = Path.Combine(directoryKey, key),
            SizeInBytes = data.Length
        };
    }

    // Identify the file type by checking that the signature and filename extension agree.
    private static string? DetectType(byte[] data, string extension)
    {
        if (extension == ".pdf" && data.AsSpan().StartsWith("%PDF-"u8) &&
            data.AsSpan(Math.Max(0, data.Length - 1024)).IndexOf("%%EOF"u8) >= 0) return "application/pdf";
        if (extension is ".jpg" or ".jpeg" && data.Length >= 4 && data[0] == 255 && data[1] == 216 &&
            data[^2] == 255 && data[^1] == 217) return "image/jpeg";
        if (extension == ".png" && data.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            data.Length >= 24 && data.AsSpan(data.Length - 8, 4).SequenceEqual("IEND"u8)) return "image/png";
        return null;
    }
}
