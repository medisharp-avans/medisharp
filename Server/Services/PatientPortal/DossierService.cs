using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces.PatientPortal;
using Server.Services.InterFaces.PatientPortal;

namespace Server.Services.PatientPortal
{
    public class DossierService(IPatientRepository repository, IConfiguration configuration) : IDossierService
    {
        /// <inheritdoc />
        public async Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultPatient(
            PagedQuery query,
            int userId)
        {
            var patient = await repository.GetPatientByUserIdAsync(userId);

            if (patient == null)
                throw new KeyNotFoundException($"Geen patiënt gevonden voor gebruiker {userId}.");

            return await repository.GetResearchResultsPagedAsync(patient.Id, query);
        }

        /// <inheritdoc />
        public async Task<(Stream Content, string ContentType, string FileName)?> GetAttachmentDownloadAsync(
            Guid attachmentId, int userId, CancellationToken cancellationToken)
        {
            var attachment = await repository.GetResearchResultAttachmentAsync(attachmentId, cancellationToken);

            if (attachment is null || attachment.ResearchResult?.Patient?.UserId != userId)
                return null;

            var root = Path.GetFullPath(configuration["Attachments:StoragePath"] ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MediSharp", "attachments"));

            var fullPath = Path.GetFullPath(Path.Combine(root, attachment.StorageKey));
            var relative = Path.GetRelativePath(root, fullPath);
            if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) || !File.Exists(fullPath))
                return null;

            var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
            return (stream, attachment.ContentType, attachment.FileName);
        }
    }
}