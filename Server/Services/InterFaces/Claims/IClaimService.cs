
namespace Server.Services.Interfaces.Claims
{
    /// <summary>
    /// Business logic for claims (declaraties) that are sent to the insurer.
    /// </summary>
    public interface IClaimService
    {
        /// <summary>
        /// Retrieves one page of the claims overview. Without a known sort column the claims
        /// are ordered on claim number.
        /// </summary>
        /// <param name="query">Search, sort and paging options.</param>
        /// <param name="status">Only claims with this status; all claims when null.</param>
        /// <param name="outcome">Only claims with this outcome; all claims when null.</param>
        /// <returns>The page, with the paging numbers.</returns>
        Task<PagedResult<ClaimOverviewDTO>> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null, ClaimOutcome? outcome = null);

        /// <summary>Counts all claims that still need to be reviewed.</summary>
        Task<int> CountToReviewAsync();

        /// <summary>
        /// Submits the selected claims to the insurer as one batch. Every line is sent with the fixed price
        /// of its treatment code. The whole batch is refused, and nothing changes, when one of the claims cannot be sent.
        /// </summary>
        /// <param name="claimIds">The selected claims.</param>
        /// <param name="sentByUserId">The logged-in administration employee (User.Id) who sends the batch.</param>
        /// <returns>The new batch and exactly what was sent to the insurer.</returns>
        /// <exception cref="ArgumentException">No claims were selected.</exception>
        /// <exception cref="KeyNotFoundException">A selected claim does not exist.</exception>
        /// <exception cref="InvalidOperationException">
        /// A selected claim is not ReadyToSend, was already submitted or has no lines.
        /// </exception>
        Task<ClaimBatchResultDTO> SubmitBatchAsync(IReadOnlyCollection<int> claimIds, int sentByUserId);

        /// <summary>
        /// Retrieves one claim with its claim lines for the claim details dialog.
        /// </summary>
        /// <param name="claimId">The claim number.</param>
        /// <returns>The claim details, or null when the claim does not exist.</returns>
        Task<ClaimDetailsDTO?> GetDetailsAsync(int claimId);

        /// <summary>
        /// Sends a processed claim to the insurer again with a corrected policy number. Only the lines that were
        /// rejected because of the policy number (and not sent again before) go back to Pending; the claim gets status
        /// Submitted and the background worker sends them. A claim that was already sent again once cannot be corrected.
        /// </summary>
        /// <param name="claimId">The claim number.</param>
        /// <param name="policyNumber">The corrected policy number; must differ from the current one.</param>
        /// <exception cref="ArgumentException">The policy number is empty or equal to the current one.</exception>
        /// <exception cref="KeyNotFoundException">The claim does not exist.</exception>
        /// <exception cref="InvalidOperationException">The claim is not processed, or has no line that can be corrected.</exception>
        Task ResubmitAsync(int claimId, string policyNumber);

        /// <summary>
        /// Takes a processed claim, of which not everything was reimbursed, out of the automatic flow (status HandledManually).
        /// </summary>
        /// <param name="claimId">The claim number.</param>
        /// <exception cref="KeyNotFoundException">The claim does not exist.</exception>
        /// <exception cref="InvalidOperationException">The claim is not processed, or everything was reimbursed.</exception>
        Task HandleManuallyAsync(int claimId);

        /// <summary>Prepares an unsent patient invoice for a confirmed, non-correctable zero reimbursement.</summary>
        Task PreparePatientInvoiceForRejectedLineAsync(int claimLineId, decimal? confirmedAmount = null);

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

        /// <summary>Routes a completed appointment to the insurer claim or prepares an uninsured patient's draft invoice.</summary>
        Task PrepareBillingForCompletedAppointmentAsync(int appointmentId);

        /// <summary>Prepares a patient invoice for a confirmed late cancellation when patient invoicing is enabled.</summary>
        Task PrepareInvoiceForLateCancellationAsync(Appointment appointment);

        /// <summary>Stages a patient invoice for the unpaid part of a partially reimbursed claim line that cannot be resubmitted.</summary>
        Task StageInvoiceForPartialReimbursementAsync(ClaimLine line);

        /// <summary>
        /// Updates the status of a claim when the requested status is part of the review workflow.
        /// Resolves the hospital employee associated with the user account before updating the claim.
        /// </summary>
        /// <param name="claimId">The ID of the claim to update.</param>
        /// <param name="userId">The ID of the logged-in user.</param>
        /// <param name="status">The requested claim status.</param>
        /// <exception cref="ArgumentException">
        /// The requested status is invalid or cannot be manually assigned.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// The user is not associated with a hospital employee.
        /// </exception>
        /// <exception cref="KeyNotFoundException">The claim does not exist.</exception>
        /// <exception cref="InvalidOperationException">
        /// The claim cannot be updated because its current status does not allow changes,
        /// or the requested status is already its current status.
        /// </exception>
        Task<string> UpdateClaimStatus(int claimId, int userId, UpdateClaimStatusRequestDTO status);

        /// <summary>
        /// Updates the submitted amount of a claim line on behalf of an administration employee.
        /// </summary>
        /// <param name="claimLineId">The ID of the claim line to update.</param>
        /// <param name="userId">The ID of the logged-in user performing the update.</param>
        /// <param name="amount">The new amount; must be greater than zero.</param>
        /// <returns>The full name of the administration employee who performed the update.</returns>
        /// <exception cref="UnauthorizedAccessException">
        /// The user is not associated with an administration employee.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="amount"/> is less than or equal to zero.
        /// </exception>
        /// <exception cref="DbUpdateException">
        /// Saving the updated amount to the database failed.
        /// </exception>
        Task UpdateClaimLineAmount(int claimLineId, int userId, decimal amount);
    }
}
