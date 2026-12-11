using Server.Models;
using Server.Models.Claims;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.DTO.Responses.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;

namespace Server.Repositories.InterFaces.Claims
{
    /// <summary>
    /// Provides data access operations specific to <see cref="Claim"/> entities.
    /// </summary>
    public interface IClaimRepository : IRepository<Claim>
    {
        /// <summary>
        /// Retrieves one page of the claims overview, after the search and the sort of <paramref name="query"/>.
        /// SortBy accepts Id, Patient, PolicyNumber, Status, LineCount, TotalAmount, ReviewedBy, CreatedAt and LastModifiedAt.
        /// </summary>
        /// <param name="query">Search, sort and paging options.</param>
        /// <param name="status">Only claims with this status; all claims when null.</param>
        /// <returns>The rows of the page and the number of rows matching the search and status.</returns>
        Task<(List<ClaimOverviewDTO> Items, int TotalCount)> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null);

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

        /// <summary>
        /// Retrieves the submitted claim lines that the insurer has not answered yet (status Pending, with a SubmittedAt),
        /// tracked, oldest first. Each line has its referral (for the treatment code) and its claim with all lines of that claim.
        /// </summary>
        Task<List<ClaimLine>> GetLinesAwaitingInsurerAsync();
    }
}
