using Server.Models.DTO.Responses;

namespace Server.Services.Interfaces.PatientPortal
{
    /// <summary>
    /// Service contract for retrieving, creating, and updating patient medical dossier data, such as research results and attachments.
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
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsAsync(PagedQuery query, int userId, ResearchResultStatus? status);

        /// <summary>
        /// Opens a readable file stream for a research result attachment owned by the specified user.
        /// </summary>
        /// <param name="attachmentId">The unique identifier of the <see cref="Attachment"/> to download.</param>
        /// <param name="userId">The unique identifier of the authenticated user requesting the file.</param>
        /// <param name="cancellationToken">Token used to cancel the operation.</param>
        /// <returns>
        /// A tuple containing the file <see cref="Stream"/>, <c>ContentType</c>, and <c>FileName</c>,
        /// or <see langword="null"/> when the attachment is not found, does not belong to the user, or the file is missing on disk.
        /// </returns>
        Task<(Stream Content, string ContentType, string FileName)?> GetAttachmentDownloadAsync(
            Guid attachmentId, int userId, CancellationToken cancellationToken);

        /// <summary>
        /// Retrieves a research result created by the acting specialist, including its patient and attachments.
        /// </summary>
        /// <param name="id">The unique identifier of the research result.</param>
        /// <param name="userId">The user ID of the specialist requesting the research result.</param>
        /// <param name="cancellationToken">Token used to cancel the operation.</param>
        /// <returns>The research result, or <see langword="null"/> when it does not exist or was created by another specialist.</returns>
        /// <exception cref="KeyNotFoundException">Thrown when the user is not a specialist.</exception>
        Task<ResearchResultOverviewResponseDTO?> GetResearchResultByIdAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Validates input and attachments, stages uploaded files outside the web root,
        /// and persists a new <see cref="ResearchResult"/> (as draft or final) for a specialist.
        /// </summary>
        /// <param name="dto">The request payload containing the research result details and optional attachments.</param>
        /// <param name="userId">The user ID of the specialist creating the research result.</param>
        /// <param name="cancellationToken">Token used to cancel the operation.</param>
        /// <returns>The created <see cref="ResearchResultOverviewResponseDTO"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="dto"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">Thrown when required fields, status, or attachment rules are invalid.</exception>
        /// <exception cref="KeyNotFoundException">Thrown when the target patient or specialist profile does not exist.</exception>
        Task<ResearchResultOverviewResponseDTO> CreateResearchResultWithAttachmentsAsync(
            CreateResearchResultsRequestDTO dto,
            int userId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Partially updates an existing draft (<see cref="ResearchResultStatus.Concept"/>)
        /// <see cref="ResearchResult"/> created by the specified specialist,
        /// supporting removal of existing attachments and staging of new attachments within limits.
        /// </summary>
        /// <param name="id">The unique identifier of the research result to update.</param>
        /// <param name="dto">The update payload containing optional fields and attachment changes.</param>
        /// <param name="userId">The user ID of the specialist performing the update.</param>
        /// <param name="cancellationToken">Token used to cancel the operation.</param>
        /// <returns>The updated <see cref="ResearchResultOverviewResponseDTO"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="dto"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">Thrown when updated fields, status, or attachment limits/signatures are invalid.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the research result is already finalized (<see cref="ResearchResultStatus.Definitief"/>).</exception>
        /// <exception cref="KeyNotFoundException">Thrown when the specialist profile or target research result does not exist, or the research result was created by a different user.</exception>
        Task<ResearchResultOverviewResponseDTO> UpdateResearchResultWithAttachmentsAsync(
            int id,
            UpdateResearchResultRequestDTO dto,
            int userId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes a draft (<see cref="ResearchResultStatus.Concept"/>) research result owned by the acting specialist,
        /// removes its database record and attachments, and cleans up associated files on disk after commit.
        /// </summary>
        /// <param name="id">The identifier of the research result to delete.</param>
        /// <param name="userId">The identifier of the authenticated user requesting deletion.</param>
        /// <param name="cancellationToken">A token to observe while waiting for the async operation to complete.</param>
        /// <exception cref="KeyNotFoundException">
        /// Thrown when the acting specialist or target research result does not exist, or the research result was created by a different user.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the research result is already finalized (<see cref="ResearchResultStatus.Definitief"/>).
        /// </exception>
        Task DeleteResearchResultAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);
    }
}