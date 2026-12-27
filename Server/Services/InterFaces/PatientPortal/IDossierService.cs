using Server.Models.DTO.Responses;

namespace Server.Services.Interfaces.PatientPortal
{
    /// <summary>
    /// Service contract for retrieving and creating patient medical dossier data, such as research results and attachments.
    /// </summary>
    public interface IDossierService
    {
        /// <summary>
        /// Retrieves a paged overview of research results for the patient or general practitioner linked to the specified user ID.
        /// </summary>
        /// <param name="query">Pagination, search term, and sorting parameters for the research results.</param>
        /// <param name="userId">The unique identifier of the authenticated user account.</param>
        /// <param name="status">Optional status filter applied directly to research results.</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing <see cref="ResearchResultOverviewResponseDTO"/> items.
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        /// Thrown when no patient or general practitioner profile is found for <paramref name="userId"/>.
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

        /// <summary>
        /// Validates input and attachments, stages uploaded files outside the web root,
        /// and persists a new <see cref="Models.PatientPortal.ResearchResult"/> (as draft or final) for a specialist.
        /// </summary>
        /// <param name="dto">The request payload containing the research result details and optional attachments.</param>
        /// <param name="userId">The user ID of the specialist creating the research result.</param>
        /// <param name="cancellationToken">Token used to cancel the operation.</param>
        /// <returns>The created <see cref="ResearchResultOverviewResponseDTO"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="dto"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">Thrown when required fields, status, or attachment rules are invalid.</exception>
        /// <exception cref="KeyNotFoundException">Thrown when the target patient or specialist profile does not exist.</exception>
        Task<ResearchResultOverviewResponseDTO> CreateResearchResultWithAttachment(
            CreateResearchResultsRequestDTO dto,
            int userId,
            CancellationToken cancellationToken = default);
    }
}