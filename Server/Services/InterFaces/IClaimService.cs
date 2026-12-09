using Server.Exceptions;
using Server.Models.Claims_and_invoices;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.Enums.Claims_and_invoices;

namespace Server.Services.InterFaces
{
    /// <summary>
    /// Business logic for claims (declaraties) that are sent to the insurer.
    /// </summary>
    public interface IClaimService
    {
        /// <summary>
        /// Retrieves one page of the claims overview. Without a sort column, claims that still need
        /// to be reviewed come first, then the most recently changed claim.
        /// </summary>
        /// <param name="query">Search, sort and paging options.</param>
        /// <param name="status">Only claims with this status; all claims when null.</param>
        /// <returns>The page, with the paging numbers.</returns>
        Task<PagedResult<ClaimOverviewDTO>> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null);

        /// <summary>
        /// Retrieves one claim with its claim lines for the claim details dialog.
        /// </summary>
        /// <param name="claimId">The claim number.</param>
        /// <returns>The claim details, or null when the claim does not exist.</returns>
        Task<ClaimDetailsDTO?> GetDetailsAsync(int claimId);

        /// <summary>Counts all claims that still need to be reviewed.</summary>
        Task<int> CountToReviewAsync();

        /// <summary>
        /// Puts a fulfilled appointment on a claim as a new claim line: on the open claim of the patient
        /// when there is one, otherwise on a new claim. Patient, policy number and amount are read from
        /// the appointment itself, never supplied by the caller.
        /// </summary>
        /// <param name="appointmentId">The fulfilled appointment.</param>
        /// <returns>The claim that now contains the line.</returns>
        /// <exception cref="KeyNotFoundException">The appointment does not exist.</exception>
        /// <exception cref="AppointmentAlreadyClaimedException">The appointment already has a claim line.</exception>
        /// <exception cref="InvalidOperationException">
        /// The appointment is not fulfilled, or has no referral with a treatment price to claim.
        /// </exception>
        Task<Claim> AddClaimLineAsync(int appointmentId);
    }
}