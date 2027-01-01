
namespace Server.Repositories.Interfaces.Claims
{
    /// <summary>
    /// Provides data access operations specific to <see cref="Claim"/> entities.
    /// </summary>
    public interface IClaimRepository : IRepository<Claim>
    {
        /// <summary>
        /// Retrieves one page of the claims overview, after the search and the sort of <paramref name="query"/>.
        /// SortBy accepts Id, Patient, PolicyNumber, Status, Outcome, LineCount, TotalAmount, ReviewedBy, CreatedAt and LastModifiedAt.
        /// </summary>
        /// <param name="query">Search, sort and paging options.</param>
        /// <param name="status">Only claims with this status; all claims when null.</param>
        /// <param name="outcome">Only claims with this outcome; all claims when null.</param>
        /// <returns>The rows of the page and the number of rows matching the search and status.</returns>
        Task<(List<ClaimOverviewDTO> Items, int TotalCount)> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null, ClaimOutcome? outcome = null);

        /// <summary>Counts all claims with status ToReview.</summary>
        Task<int> CountToReviewAsync();

        /// <summary>
        /// Retrieves the claims to submit, tracked, with their lines and the treatment code of each line
        /// (line → appointment → referral → treatment code). Ids that do not exist are left out.
        /// </summary>
        /// <param name="claimIds">The selected claims.</param>
        Task<List<Claim>> GetForSubmissionAsync(IReadOnlyCollection<int> claimIds);

        /// <summary>Finds the administration employee that belongs to a user account.</summary>
        /// <param name="userId">The id of the user (User.Id), not of the employee.</param>
        /// <returns>The employee, or null when the user is not an administration employee.</returns>
        Task<AdministrationEmployee?> GetAdministrationEmployeeByUserIdAsync(int userId);

        /// <summary>Adds a new claim batch to the context. Call SaveChangesAsync to store it.</summary>
        Task AddBatchAsync(ClaimBatch batch);

        /// <summary>Retrieves one claim, tracked, with all its lines, to correct and send it again.</summary>
        /// <returns>The claim, or null when it does not exist.</returns>
        Task<Claim?> GetForResubmissionAsync(int claimId);

        /// <summary>
        /// Retrieves the submitted claim lines that the insurer has not answered yet (status Pending, with a SubmittedAt),
        /// tracked, oldest first. Each line has its referral (for the treatment code) and its claim with all lines of that claim.
        /// </summary>
        Task<List<ClaimLine>> GetLinesAwaitingInsurerAsync();

        /// <summary>
        /// Retrieves one claim with all its claim lines for the details dialog.
        /// </summary>
        /// <param name="claimId">The claim number.</param>
        /// <returns>The claim details, or null when the claim does not exist.</returns>
        Task<ClaimDetailsDTO?> GetDetailsAsync(int claimId);

        /// <summary>Reads what is needed to claim an appointment: patient, policy number, status and the treatment price.</summary>
        /// <returns>The data, or null when the appointment does not exist.</returns>
        Task<ClaimableAppointment?> GetClaimableAppointmentAsync(int appointmentId);

        /// <summary>
        /// Adds a line for the appointment to the open claim (ToReview) of the patient, or to a new claim when
        /// there is none. Retries when another request changed the open claim at the same time.
        /// </summary>
        /// <exception cref="AppointmentAlreadyClaimedException">The appointment already has a claim line.</exception>
        Task<Claim> AddLineToOpenClaimAsync(int patientId, string policyNumber, int appointmentId, decimal amount);

        /// <summary>Adds a draft invoice to the current unit of work if the appointment has not been invoiced yet.</summary>
        Task StageDraftInvoiceAsync(Invoice invoice);

        /// <summary>Loads the claim line with an update lock held by the current transaction.</summary>
        Task<ClaimLine?> LockClaimLineForInvoicingAsync(int claimLineId);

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

        /// <summary>
        /// Updates the amount of a specific claim line and records the employee who updated it.
        /// </summary>
        /// <param name="claimLineId">The ID of the claim line to update.</param>
        /// <param name="amount">The new amount for the claim line.</param>
        /// <exception cref="KeyNotFoundException">The claim line does not exist.</exception>
        /// <exception cref="DbUpdateException">Persisting the updated amount to the database failed.</exception>
        Task UpdateAmount(int claimLineId, decimal amount);
    }
}
