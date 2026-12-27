using Server.Models.DTO.Responses;

namespace Server.Services.PatientPortal
{
    /// <summary>
    /// Service implementation for retrieving and creating patient research results and attachments.
    /// </summary>
    public class DossierService(
        IPatientRepository repository,
        IPlanningRepository planningRepository,
        IConfiguration configuration) : IDossierService
    {
        private const int MaxAttachments = 5;
        private const long PerFileLimit = 10 * 1024 * 1024;
        private const long TotalLimit = 25 * 1024 * 1024;

        /// <inheritdoc />
        public async Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResult(
            PagedQuery query,
            int userId,
            ResearchResultStatus? status)
        {
            var patient = await repository.GetPatientByUserIdAsync(userId);
            var generalPractitioner = await repository.GetGeneralPractitionerByUserIdAsync(userId);

            if (patient != null && generalPractitioner == null)
            {
                return await repository.GetResearchResultsPagedForPatientAsync(patient.Id, query, status);
            }

            if (generalPractitioner != null)
            {
                return await repository.GetResearchResultsPagedForGeneralPractitionerAsync(generalPractitioner.Id, query, status);
            }

            throw new KeyNotFoundException(message: "De gebruiker die de actie wilde uitvoeren kon niet worden gevonden.");
        }

        /// <inheritdoc />
        public async Task<(Stream Content, string ContentType, string FileName)?> GetAttachmentDownloadAsync(
            Guid attachmentId, int userId, CancellationToken cancellationToken)
        {
            var patient = await repository.GetPatientByUserIdAsync(userId);
            var generalPractitioner = await repository.GetGeneralPractitionerByUserIdAsync(userId);

            if (patient == null && generalPractitioner == null)
                throw new KeyNotFoundException("De gebruiker die de actie wilde uitvoeren kon niet worden gevonden.");

            Attachment? attachment;

            if (patient != null && generalPractitioner == null)
            {
                attachment = await repository.GetResearchResultAttachmentAsyncForPatient(
                    attachmentId, patient.Id, cancellationToken);
            }
            else if (generalPractitioner != null)
            {
                attachment = await repository.GetResearchResultAttachmentAsyncForGeneralPractitioner(
                    attachmentId, generalPractitioner.Id, cancellationToken);
            }
            else
            {
                return null;
            }

            if (attachment == null)
                return null;

            var fullPath = AttachmentStorageHelper.TryResolveSafePath(configuration, attachment.StorageKey);
            if (fullPath is null || !File.Exists(fullPath))
                return null;

            var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
            return (stream, attachment.ContentType, attachment.FileName);
        }

        /// <inheritdoc />
        public async Task<ResearchResultOverviewResponseDTO> CreateResearchResultWithAttachment(
            CreateResearchResultsRequestDTO dto,
            int userId,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(dto.Type))
                throw new ArgumentException("Onderzoekstype is verplicht.", nameof(dto));

            if (!Enum.IsDefined(dto.Status))
                throw new ArgumentException("Ongeldige status voor onderzoeksresultaat.", nameof(dto));

            var files = dto.Attachments;
            if (files.Count > MaxAttachments ||
                files.Any(file => file.Length <= 0 || file.Length > PerFileLimit) ||
                files.Sum(file => file.Length) > TotalLimit)
            {
                throw new ArgumentException(
                    "Kies maximaal 5 PDF-, JPG- of PNG-bestanden van maximaal 10 MB per bestand en 25 MB samen.",
                    nameof(dto));
            }

            var patientExists = await repository.PatientExistsAsync(dto.PatientId, cancellationToken);
            if (!patientExists)
                throw new KeyNotFoundException("De opgegeven patiënt kon niet worden gevonden.");

            var specialist = await planningRepository.GetSpecialistAsync(userId);
            if (specialist == null)
                throw new KeyNotFoundException("De gebruiker die deze actie probeert uit te voeren bestaat niet of is geen specialist");

            var researchResult = new ResearchResult
            {
                PatientId = dto.PatientId,
                EnteredById = userId,
                Status = dto.Status,
                Type = dto.Type.Trim(),
                Value = Optional(dto.Value),
                Note = Optional(dto.Note),
                ReleasedAt = dto.Status == ResearchResultStatus.Definitief ? DateTime.UtcNow : null
            };

            var directoryKey = Guid.NewGuid().ToString("N");
            var root = AttachmentStorageHelper.GetStorageRoot(configuration);
            var directory = Path.Combine(root, directoryKey);
            var committed = false;

            try
            {
                foreach (var file in files)
                {
                    var attachment = await AttachmentStagingHelper.StageAttachmentAsync(
                        file, directory, directoryKey, cancellationToken);

                    if (attachment is null)
                        throw new ArgumentException(
                            "Kies maximaal 5 PDF-, JPG- of PNG-bestanden van maximaal 10 MB per bestand en 25 MB samen.",
                            nameof(dto));

                    attachment.UploadedById = userId;
                    researchResult.Attachments.Add(attachment);
                }

                var created = await repository.AddResearchResultAsync(researchResult, cancellationToken);
                committed = true;
                return created;
            }
            finally
            {
                if (!committed && Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        private static string? Optional(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}