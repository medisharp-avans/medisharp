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

        /// <summary>Counts all claims with status ToReview.</summary>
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

    }
}
