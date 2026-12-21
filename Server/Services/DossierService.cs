using Microsoft.EntityFrameworkCore;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    public class DossierService(IPatientRepository repository) : IDossierService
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

        //public async Task<(Stream Content, string ContentType, string FileName)?> DownloadAttachmentAsync(
        //    Guid attachmentId,
        //    int userId,
        //    CancellationToken cancellationToken)
        //{
        //    var attachment = await context.Attachments
        //        .AsNoTracking()
        //        .Include(a => a.ResearchResult)
        //            .ThenInclude(r => r!.Patient) // of de koppeling via dossier/patiënt op jouw model
        //        .FirstOrDefaultAsync(a => a.Id == attachmentId && a.ResearchResultId != null, cancellationToken);

        //    if (attachment is null || attachment.ResearchResult?.Patient?.UserId != userId)
        //        return null;

        //    var stream = await fileStorageService.OpenReadAsync(attachment.StorageKey, cancellationToken);
        //    if (stream is null)
        //        return null;

        //    var contentType = string.IsNullOrWhiteSpace(attachment.ContentType)
        //        ? "application/octet-stream"
        //        : attachment.ContentType;

        //    return (stream, contentType, attachment.FileName);
        //}
    }
}