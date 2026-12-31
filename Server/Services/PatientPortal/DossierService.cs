using Server.Models.DTO.Responses;

namespace Server.Services.PatientPortal
{
    /// <summary>
    /// Service implementation for retrieving and creating patient research results and attachments.
    /// </summary>
    public class DossierService(
        IResearchResultRepository repository,
        IPatientRepository patientRepository,
        IPlanningRepository planningRepository,
        IConfiguration configuration,
        ILogger<DossierService>? logger = null) : IDossierService
    {
        private const int MaxAttachments = 5;
        private const long PerFileLimit = 10 * 1024 * 1024;
        private const long TotalLimit = 25 * 1024 * 1024;

        /// <inheritdoc />
        public async Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsAsync(
            PagedQuery query,
            int userId,
            ResearchResultStatus? status)
        {
            var patient = await patientRepository.GetPatientByUserIdAsync(userId);
            var generalPractitioner = await patientRepository.GetGeneralPractitionerByUserIdAsync(userId);
            var specialist = await planningRepository.GetSpecialistAsync(userId);

            if (patient != null && generalPractitioner == null && specialist == null)
            {
                return await repository.GetResearchResultsPagedForPatientAsync(patient.Id, query, status);
            }

            if (generalPractitioner != null && specialist == null)
            {
                return await repository.GetResearchResultsPagedForGeneralPractitionerAsync(generalPractitioner.Id, query, status);
            }

            if (specialist != null)
            {
                return await repository.GetResearchResultsPagedForSpecialistAsync(specialist.UserId, query, status);
            }

            throw new KeyNotFoundException(message: "De gebruiker die de actie wilde uitvoeren kon niet worden gevonden.");
        }

        /// <inheritdoc />
        public async Task<(Stream Content, string ContentType, string FileName)?> GetAttachmentDownloadAsync(
            Guid attachmentId, int userId, CancellationToken cancellationToken)
        {
            var patient = await patientRepository.GetPatientByUserIdAsync(userId);
            var generalPractitioner = await patientRepository.GetGeneralPractitionerByUserIdAsync(userId);
            var specialist = await planningRepository.GetSpecialistAsync(userId);

            if (patient == null && generalPractitioner == null && specialist == null)
                throw new KeyNotFoundException("De gebruiker die de actie wilde uitvoeren kon niet worden gevonden.");

            Attachment? attachment;

            if (patient != null && generalPractitioner == null && specialist == null)
            {
                attachment = await repository.GetResearchResultAttachmentForPatientAsync(
                    attachmentId, patient.Id, cancellationToken);
            }
            else if (generalPractitioner != null && specialist == null)
            {
                attachment = await repository.GetResearchResultAttachmentForGeneralPractitionerAsync(
                    attachmentId, generalPractitioner.Id, cancellationToken);
            }
            else if (specialist != null)
            {
                attachment = await repository.GetResearchResultAttachmentForSpecialistAsync(
                    attachmentId, specialist.UserId, cancellationToken);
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
        public async Task<ResearchResultOverviewResponseDTO?> GetResearchResultByIdAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var specialist = await planningRepository.GetSpecialistAsync(userId);
            if (specialist == null)
                throw new KeyNotFoundException(message: "De gebruiker die deze actie probeert uit te voeren bestaat niet of is geen specialist");

            return await repository.GetResearchResultByIdForSpecialistAsync(id, specialist.UserId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<ResearchResultOverviewResponseDTO> CreateResearchResultWithAttachmentsAsync(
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

            var patientExists = await patientRepository.PatientExistsAsync(dto.PatientId, cancellationToken);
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

        /// <inheritdoc />
        public async Task<ResearchResultOverviewResponseDTO> UpdateResearchResultWithAttachmentsAsync(
            int id,
            UpdateResearchResultRequestDTO dto,
            int userId,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            cancellationToken.ThrowIfCancellationRequested();

            var specialist = await planningRepository.GetSpecialistAsync(userId);
            if (specialist == null)
                throw new KeyNotFoundException("De gebruiker die deze actie probeert uit te voeren bestaat niet of is geen specialist");

            var existing = await repository.GetResearchResultForUpdateAsync(id, cancellationToken);
            if (existing == null)
                throw new KeyNotFoundException("Het opgegeven onderzoeksresultaat kon niet worden gevonden.");

            // Another specialist's result is reported as not found, so its existence is not revealed.
            if (existing.EnteredById != userId)
                throw new KeyNotFoundException("Het opgegeven onderzoeksresultaat kon niet worden gevonden.");

            if (existing.Status != ResearchResultStatus.Concept)
                throw new InvalidOperationException("Een definitief onderzoeksresultaat kan niet meer worden aangepast.");

            if (dto.Type is not null && string.IsNullOrWhiteSpace(dto.Type))
                throw new ArgumentException("Onderzoekstype mag niet leeg zijn.", nameof(dto));

            if (dto.Status.HasValue && !Enum.IsDefined(dto.Status.Value))
                throw new ArgumentException("Ongeldige status voor onderzoeksresultaat.", nameof(dto));

            var removeIds = dto.RemoveAttachmentIds.Distinct().ToHashSet();
            var attachmentsToRemove = existing.Attachments
                .Where(a => removeIds.Contains(a.Id))
                .ToList();

            var resultingAttachmentCount = existing.Attachments.Count - attachmentsToRemove.Count + dto.NewAttachments.Count;
            if (resultingAttachmentCount > MaxAttachments)
            {
                throw new ArgumentException(
                    "Een onderzoeksresultaat mag maximaal 5 bijlagen bevatten.",
                    nameof(dto));
            }

            var newFiles = dto.NewAttachments;
            if (newFiles.Any(file => file.Length <= 0 || file.Length > PerFileLimit) ||
                newFiles.Sum(file => file.Length) > TotalLimit)
            {
                throw new ArgumentException(
                    "Kies maximaal 5 PDF-, JPG- of PNG-bestanden van maximaal 10 MB per bestand en 25 MB samen.",
                    nameof(dto));
            }

            if (dto.Type is not null)
                existing.Type = dto.Type.Trim();

            if (dto.Value is not null)
                existing.Value = Optional(dto.Value);

            if (dto.Note is not null)
                existing.Note = Optional(dto.Note);

            if (dto.Status.HasValue)
            {
                existing.Status = dto.Status.Value;
                if (dto.Status.Value == ResearchResultStatus.Definitief && !existing.ReleasedAt.HasValue)
                    existing.ReleasedAt = DateTime.UtcNow;
            }

            var directoryKey = Guid.NewGuid().ToString("N");
            var root = AttachmentStorageHelper.GetStorageRoot(configuration);
            var directory = Path.Combine(root, directoryKey);
            var committed = false;

            try
            {
                foreach (var file in newFiles)
                {
                    var attachment = await AttachmentStagingHelper.StageAttachmentAsync(
                        file, directory, directoryKey, cancellationToken);

                    if (attachment is null)
                        throw new ArgumentException(
                            "Kies maximaal 5 PDF-, JPG- of PNG-bestanden van maximaal 10 MB per bestand en 25 MB samen.",
                            nameof(dto));

                    attachment.UploadedById = userId;
                    attachment.ResearchResult = existing;
                    attachment.ResearchResultId = existing.Id;
                    existing.Attachments.Add(attachment);
                }

                var updated = await repository.UpdateResearchResultAsync(existing, attachmentsToRemove, cancellationToken);
                committed = true;

                AttachmentStorageHelper.DeleteRemovedFilesFromDisk(configuration, attachmentsToRemove, logger);
                return updated;
            }
            finally
            {
                if (!committed && Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        /// <inheritdoc />
        public async Task DeleteResearchResultAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var specialist = await planningRepository.GetSpecialistAsync(userId);
            if (specialist == null)
                throw new KeyNotFoundException("De gebruiker die deze actie probeert uit te voeren bestaat niet of is geen specialist");

            var existing = await repository.GetResearchResultForUpdateAsync(id, cancellationToken);
            if (existing == null)
                throw new KeyNotFoundException("Het opgegeven onderzoeksresultaat kon niet worden gevonden.");

            // Another specialist's result is reported as not found, so its existence is not revealed.
            if (existing.EnteredById != userId)
                throw new KeyNotFoundException("Het opgegeven onderzoeksresultaat kon niet worden gevonden.");

            if (existing.Status != ResearchResultStatus.Concept)
                throw new InvalidOperationException("Een definitief onderzoeksresultaat kan niet meer worden verwijderd.");

            var attachmentsToDelete = existing.Attachments.ToList();

            await repository.DeleteResearchResultAsync(existing, cancellationToken);

            AttachmentStorageHelper.DeleteRemovedFilesFromDisk(configuration, attachmentsToDelete, logger);
        }

        private static string? Optional(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}