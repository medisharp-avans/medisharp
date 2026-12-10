using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.DTO.Responses.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;

namespace Server.Services.InterFaces.Claims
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

        /// <summary>Counts all claims that still need to be reviewed.</summary>
        Task<int> CountToReviewAsync();

        /// <summary>
        /// Submits the selected claims to the insurer as one batch (DEC-01). Every line is sent with the fixed price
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
    }
}
