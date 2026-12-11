using Server.Models.Claims_and_invoices;
using Server.Models.DTO;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.Enums.Claims_and_invoices;
using Server.Exceptions;

namespace Server.Repositories.InterFaces
{
    /// <summary>
    /// Provides data access operations specific to <see cref="Claim"/> entities.
    /// </summary>
    public interface IClaimRepository : IRepository<Claim>
    {
        /// <summary>
        /// Retrieves one page of the claims overview, after the search and the sort of <paramref name="query"/>.
        /// SortBy accepts Id, Patient, EncryptedPolicyNumber, Status, LineCount, TotalAmount, ReviewedBy, CreatedAt and LastModifiedAt.
        /// </summary>
        /// <param name="query">Search, sort and paging options.</param>
        /// <param name="status">Only claims with this status; all claims when null.</param>
        /// <returns>The rows of the page and the number of rows matching the search and status.</returns>
        Task<(List<ClaimOverviewDTO> Items, int TotalCount)> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null);

        /// <summary>
        /// Retrieves one claim with all its claim lines for the details dialog.
        /// </summary>
        /// <param name="claimId">The claim number.</param>
        /// <returns>The claim details, or null when the claim does not exist.</returns>
        Task<ClaimDetailsDTO?> GetDetailsAsync(int claimId);

        /// <summary>
        /// Counts all claims with status ToReview.
        /// </summary>
        Task<int> CountToReviewAsync();

        /// <summary>Reads what is needed to claim an appointment: patient, policy number, status and the treatment price.</summary>
        /// <returns>The data, or null when the appointment does not exist.</returns>
        Task<ClaimableAppointment?> GetClaimableAppointmentAsync(int appointmentId);

        /// <summary>
        /// Adds a line for the appointment to the open claim (ToReview) of the patient, or to a new claim when
        /// there is none. Retries when another request changed the open claim at the same time.
        /// </summary>
        /// <exception cref="AppointmentAlreadyClaimedException">The appointment already has a claim line.</exception>
        Task<Claim> AddLineToOpenClaimAsync(int patientId, string policyNumber, int appointmentId, decimal amount);

        /// <summary>
        /// Retrieves the hospital employee ID associated with a user account.
        /// </summary>
        /// <param name="userId">The ID of the user account.</param>
        /// <returns>The hospital employee ID, or null when the user is not a hospital employee.</returns>
        Task<int?> GetHospitalEmployeeIdByUserIdAsync(int userId);

        /// <summary>
        /// Updates the status of a claim and records the employee who reviewed it.
        /// </summary>
        /// <param name="claimId">The ID of the claim to update.</param>
        /// <param name="hospitalUserId">The ID of the hospital employee performing the update.</param>
        /// <param name="status">The new claim status.</param>
        /// <exception cref="KeyNotFoundException">The claim does not exist.</exception>
        /// <exception cref="InvalidOperationException">
        /// The claim cannot be updated because its current status does not allow changes,
        /// or the requested status is already its current status.
        /// </exception>
        Task UpdateStatus(int claimId, int hospitalUserId, ClaimStatus status);

        Task UpdateAmount(int claimId, int userId, decimal amount);
    }
}
