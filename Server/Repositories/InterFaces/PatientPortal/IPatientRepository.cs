using Server.Models;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;

namespace Server.Repositories.Interfaces.PatientPortal
{
    /// <summary>
    /// Repository contract for querying <see cref="Patient"/> entities, patient-scoped research results, and their attachments.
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
        /// Retrieves the GeneralPractitioner profile linked to the specified user account ID.
        /// </summary>
        /// <param name="userId">The unique identifier of the user account.</param>
        /// <returns>
        /// The matching <see cref="GeneralPractitioner"/> entity, or <see langword="null"/> if no GeneralPractitioner is linked to <paramref name="userId"/>.
        /// </returns>
        Task<GeneralPractitioner?> GetGeneralPractitionerByUserIdAsync(int userId);

        /// <summary>
        /// Retrieves a filtered, sorted, and paged overview of research results for a given patient.
        /// </summary>
        /// <param name="patientId">The unique identifier of the patient whose research results are queried.</param>
        /// <param name="query">Pagination, search term, status filter, and sorting parameters.</param>
        /// <param name="status">The given status to filter by for patient research results</param>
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
        /// <param name="query">Pagination, search term, status filter, and sorting parameters.</param>
        /// <param name="status">The given status to filter by for general practitioners research results</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing the mapped <see cref="ResearchResultOverviewResponseDTO"/> items,
        /// normalized page number and page size, and total matching item count.
        /// </returns>
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedForGeneralPractitionerAsync(
            int generalPractitionerId,
            PagedQuery query, 
            ResearchResultStatus? status);

        /// <summary>
        /// Retrieves a research result attachment by ID together with its parent research result and patient ownership data.
        /// </summary>
        /// <param name="attachmentId">The unique identifier of the <see cref="Attachment"/>.</param>
        /// <param name="patientId">The patient id to be filtered by.</param>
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
        /// <param name="generalPractitionerId">The general practitioner id to be filtered by.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>
        /// The matching <see cref="Attachment"/> entity, or <see langword="null"/> if no matching research result attachment exists.
        /// </returns>
        Task<Attachment?> GetResearchResultAttachmentAsyncForGeneralPractitioner(
            Guid attachmentId,
            int generalPractitionerId,
            CancellationToken cancellationToken);
    }
}
