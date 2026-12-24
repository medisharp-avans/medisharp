using Server.Models.DTO.Responses;

namespace Server.Services.Interfaces.PatientPortal
{
    /// <summary>
    /// Service contract for retrieving patient medical dossier data, such as research results and attachments.
    /// </summary>
    public interface IDossierService
    {
        /// <summary>
        /// Retrieves a paged overview of research results for the patient linked to the specified user ID.
        /// </summary>
        /// <param name="query">Pagination, search term, and sorting parameters for the research results.</param>
        /// <param name="userId">The unique identifier of the user account whose patient dossier is requested.</param>
        /// <param name="status">The status to directly filter research results by</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing <see cref="ResearchResultOverviewResponseDTO"/> items for the patient.
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        /// Thrown when no patient profile is found for <paramref name="userId"/>.
        /// </exception>
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResult(PagedQuery query, int userId, ResearchResultStatus? status);

        /// <summary>
        /// Opens a readable file stream for a research result attachment owned by the specified user.
        /// </summary>
        /// <param name="attachmentId">The unique identifier of the <see cref="Models.Attachment"/> to download.</param>
        /// <param name="userId">The unique identifier of the authenticated user requesting the file.</param>
        /// <param name="cancellationToken">Token used to cancel the operation.</param>
        /// <returns>
        /// A tuple containing the file <see cref="Stream"/>, <c>ContentType</c>, and <c>FileName</c>,
        /// or <see langword="null"/> when the attachment is not found, does not belong to the user, or the file is missing on disk.
        /// </returns>
        Task<(Stream Content, string ContentType, string FileName)?> GetAttachmentDownloadAsync(
            Guid attachmentId, int userId, CancellationToken cancellationToken);
    }
}
