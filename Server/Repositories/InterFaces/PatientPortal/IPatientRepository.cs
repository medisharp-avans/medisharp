using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;

namespace Server.Repositories.Interfaces.PatientPortal
{
    /// <summary>
    /// Repository contract for querying <see cref="Patient"/> entities, patient-scoped research results, and their attachments,
    /// as well as persisting and updating research results.
    /// </summary>
    public interface IPatientRepository : IRepository<Patient>
    {
        /// <summary>
        /// Retrieves the patient profile linked to the specified user account ID.
        /// </summary>
        /// <param name="userId">The unique identifier of the user account.</param>
        /// <returns>
        /// The matching <see cref="Patient"/> entity, or <see langword="null"/> if no patient is linked to <paramref name="userId"/>.
        /// </returns>
        Task<Patient?> GetPatientByUserIdAsync(int userId);

        /// <summary>
        /// Checks whether a patient record exists for the specified patient ID.
        /// </summary>
        /// <param name="patientId">The unique identifier of the patient.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>
        /// <see langword="true"/> if a patient with <paramref name="patientId"/> exists; otherwise <see langword="false"/>.
        /// </returns>
        Task<bool> PatientExistsAsync(int patientId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves the GeneralPractitioner profile linked to the specified user account ID.
        /// </summary>
        /// <param name="userId">The unique identifier of the user account.</param>
        /// <returns>
        /// The matching <see cref="GeneralPractitioner"/> entity, or <see langword="null"/> if no GeneralPractitioner is linked to <paramref name="userId"/>.
        /// </returns>
        Task<GeneralPractitioner?> GetGeneralPractitionerByUserIdAsync(int userId);

        Task<ResearchResultOverviewResponseDTO?> GetResearchResultByIdForSpecialistAsync(
            int researchResultId,
            int specialistUserId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves a filtered, sorted, and paged overview of research results for a given patient.
        /// </summary>
        /// <param name="patientId">The unique identifier of the patient whose research results are queried.</param>
        /// <param name="query">Pagination, search term, and sorting parameters.</param>
        /// <param name="status">Optional status filter applied to patient research results.</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing the mapped <see cref="ResearchResultOverviewResponseDTO"/> items,
        /// normalized page number and page size, and total matching item count.
        /// </returns>
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedForPatientAsync(
            int patientId,
            PagedQuery query,
            ResearchResultStatus? status);

        /// <summary>
        /// Retrieves a filtered, sorted, and paged overview of research results for patients assigned to a given general practitioner.
        /// </summary>
        /// <param name="generalPractitionerId">The unique identifier of the general practitioner whose patients' research results are queried.</param>
        /// <param name="query">Pagination, search term, and sorting parameters.</param>
        /// <param name="status">Optional status filter applied to general practitioners' research results.</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing the mapped <see cref="ResearchResultOverviewResponseDTO"/> items,
        /// normalized page number and page size, and total matching item count.
        /// </returns>
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedForGeneralPractitionerAsync(
            int generalPractitionerId,
            PagedQuery query,
            ResearchResultStatus? status);

        /// <summary>
        /// Retrieves a filtered, sorted, and paged overview of research results for specialist.
        /// </summary>
        /// <param name="specialistId">The unique identifier of the specialist whose patients' research results are queried.</param>
        /// <param name="query">Pagination, search term, and sorting parameters.</param>
        /// <param name="status">Optional status filter applied to general practitioners' research results.</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing the mapped <see cref="ResearchResultOverviewResponseDTO"/> items,
        /// normalized page number and page size, and total matching item count.
        /// </returns>
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedForSpecialistAsync(
            int specialistId,
            PagedQuery query,
            ResearchResultStatus? status = null);

        /// <summary>
        /// Retrieves a research result attachment by ID together with its parent research result and patient ownership data.
        /// </summary>
        /// <param name="attachmentId">The unique identifier of the <see cref="Attachment"/>.</param>
        /// <param name="patientId">The patient ID to filter by.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>
        /// The matching <see cref="Attachment"/> entity, or <see langword="null"/> if no matching research result attachment exists.
        /// </returns>
        Task<Attachment?> GetResearchResultAttachmentAsyncForPatient(
            Guid attachmentId,
            int patientId,
            CancellationToken cancellationToken);

        /// <summary>
        /// Retrieves a research result attachment by ID together with its parent research result and general practitioner ownership data.
        /// </summary>
        /// <param name="attachmentId">The unique identifier of the <see cref="Attachment"/>.</param>
        /// <param name="generalPractitionerId">The general practitioner ID to filter by.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>
        /// The matching <see cref="Attachment"/> entity, or <see langword="null"/> if no matching research result attachment exists.
        /// </returns>
        Task<Attachment?> GetResearchResultAttachmentAsyncForGeneralPractitioner(
            Guid attachmentId,
            int generalPractitionerId,
            CancellationToken cancellationToken);

        /// <summary>
        /// Retrieves a research result attachment by ID together with its parent research result and specialist ownership data.
        /// </summary>
        /// <param name="attachmentId">The unique identifier of the <see cref="Attachment"/>.</param>
        /// <param name="specialistId">The specialist ID to filter by.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>
        /// The matching <see cref="Attachment"/> entity, or <see langword="null"/> if no matching research result attachment exists.
        /// </returns>
        Task<Attachment?> GetResearchResultAttachmentAsyncForSpecialist(
            Guid attachmentId,
            int specialistId,
            CancellationToken cancellationToken);

        /// <summary>
        /// Saves a new <see cref="ResearchResult"/> (including any staged attachments) to the database
        /// and returns its mapped <see cref="ResearchResultOverviewResponseDTO"/>.
        /// </summary>
        /// <param name="researchResult">The <see cref="ResearchResult"/> entity to persist.</param>
        /// <param name="cancellationToken">Token used to cancel the database operation.</param>
        /// <returns>The mapped <see cref="ResearchResultOverviewResponseDTO"/> for the created research result.</returns>
        /// <exception cref="Microsoft.EntityFrameworkCore.DbUpdateException">Thrown when persisting the entity fails.</exception>
        Task<ResearchResultOverviewResponseDTO> AddResearchResultAsync(
            ResearchResult researchResult,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves a tracked <see cref="ResearchResult"/> including its <see cref="ResearchResult.Attachments"/>
        /// for deletion or update validation.
        /// </summary>
        /// <param name="researchResultId">The identifier of the research result to retrieve.</param>
        /// <param name="cancellationToken">A token to observe while waiting for the async operation to complete.</param>
        /// <returns>
        /// The matching tracked <see cref="ResearchResult"/> with attachments loaded, or <see langword="null"/> if not found.
        /// </returns>
        Task<ResearchResult?> GetResearchResultForUpdateAsync(
            int researchResultId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Permanently deletes the specified <see cref="ResearchResult"/> and all of its tracked attachments
        /// from the database within a single save operation.
        /// </summary>
        /// <param name="researchResult">The tracked research result entity (with its attachments loaded) to delete.</param>
        /// <param name="cancellationToken">A token to observe while waiting for the async operation to complete.</param>
        /// <exception cref="DbUpdateConcurrencyException">
        /// Thrown when an optimistic concurrency conflict occurs while deleting the research result or an attachment.
        /// </exception>
        /// <exception cref="DbUpdateException">
        /// Thrown when a database constraint or persistence error occurs during deletion.
        /// </exception>
        Task DeleteResearchResultAsync(
            ResearchResult researchResult,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Saves changes to a tracked <see cref="ResearchResult"/>, removes specified attachments,
        /// and returns the updated <see cref="ResearchResultOverviewResponseDTO"/>.
        /// </summary>
        /// <param name="researchResult">The tracked <see cref="ResearchResult"/> entity with applied changes.</param>
        /// <param name="attachmentsToRemove">Existing <see cref="Attachment"/> entities to delete from the database.</param>
        /// <param name="cancellationToken">Token used to cancel the database operation.</param>
        /// <returns>The mapped <see cref="ResearchResultOverviewResponseDTO"/> for the updated research result.</returns>
        /// <exception cref="Microsoft.EntityFrameworkCore.DbUpdateException">Thrown when persisting changes fails.</exception>
        Task<ResearchResultOverviewResponseDTO> UpdateResearchResultAsync(
            ResearchResult researchResult,
            IReadOnlyCollection<Attachment> attachmentsToRemove,
            CancellationToken cancellationToken = default);
    }
}