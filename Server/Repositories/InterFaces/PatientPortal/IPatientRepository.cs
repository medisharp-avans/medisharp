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
    }
}