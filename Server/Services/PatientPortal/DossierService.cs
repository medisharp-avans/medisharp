using Server.Models.DTO.Responses;

namespace Server.Services.PatientPortal
{
    public class DossierService(IPatientRepository repository, IConfiguration configuration) : IDossierService
    {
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
    }
}
