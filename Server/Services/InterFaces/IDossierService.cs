using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces
{
    /// <summary>
    /// Service contract for retrieving patient medical dossier data, such as research results.
    /// </summary>
    public interface IDossierService
    {
        /// <summary>
        /// Retrieves a paged overview of research results for the patient linked to the specified user ID.
        /// </summary>
        /// <param name="query">Pagination, search term, and sorting parameters for the research results.</param>
        /// <param name="userId">The unique identifier of the user account whose patient dossier is requested.</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing <see cref="ResearchResultOverviewResponseDTO"/> items for the patient.
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        /// Thrown when no patient profile is found for <paramref name="userId"/>.
        /// </exception>
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultPatient(PagedQuery query, int userId);
        //Task<(Stream Content, string ContentType, string FileName)?> DownloadAttachmentAsync(
        //    Guid attachmentId,
        //    int userId,
        //    CancellationToken cancellationToken);
    }
}