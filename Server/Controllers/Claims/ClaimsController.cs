using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.DTO.Common;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Requests.Claims;
using Server.Models.DTO.Responses;
using Server.Models.DTO.Responses.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;

namespace Server.Controllers.Claims
{
    /// <summary>
    /// Claims (declaraties) for the hospital administration (user story DEC-01).
    /// </summary>
    [Route("api/[controller]")]
    // Only the hospital administration handles claims (AC-DEC-01_3).
    [Authorize(Roles = nameof(UserRole.Administratiemedewerker))]
    public class ClaimsController(IClaimService _service) : BaseApiController
    {
        /// <summary>
        /// Retrieves one page of the claims overview, with optional search, status filter and sort.
        /// SortBy: Id, Patient, PolicyNumber, Status, LineCount, TotalAmount, ReviewedBy, CreatedAt or LastModifiedAt.
        /// Without a sort column, claims with status ToReview come first.
        /// </summary>
        /// <param name="query">Search term, sort column and direction, page and page size.</param>
        /// <param name="status">Only claims with this status; all claims when empty.</param>
        /// <response code="200">Returns one page of the claims overview.</response>
        /// <response code="400">Invalid search or paging values.</response>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResult<ClaimOverviewDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PagedResult<ClaimOverviewDTO>>> GetOverview(
            [FromQuery] PagedQuery query,
            [FromQuery] ClaimStatus? status = null)
        {
            return Ok(await _service.GetOverviewPageAsync(query, status));
        }

        /// <summary>Counts all claims that still need to be reviewed, for the notice above the overview.</summary>
        /// <response code="200">Returns the number of claims with status ToReview.</response>
        [HttpGet("to-review-count")]
        [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
        public async Task<ActionResult<int>> GetToReviewCount()
        {
            return Ok(await _service.CountToReviewAsync());
        }

        /// <summary>
        /// Submits the selected claims to the insurer as one batch. Each line is sent with the fixed price of its
        /// treatment code. When one claim cannot be sent, the whole batch is refused and nothing changes.
        /// </summary>
        /// <param name="request">The ids of the selected claims.</param>
        /// <response code="200">The new batch and exactly what was sent to the insurer.</response>
        /// <response code="400">No claims selected.</response>
        /// <response code="401">Not logged in.</response>
        /// <response code="404">A selected claim does not exist.</response>
        /// <response code="409">A selected claim is not ready to send, was already submitted or has no treatments.</response>
        [HttpPost("batches")]
        [ProducesResponseType(typeof(ClaimBatchResultDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ClaimBatchResultDTO>> SubmitBatch(SubmitClaimBatchRequestDTO request)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            try
            {
                return Ok(await _service.SubmitBatchAsync(request.ClaimIds, userId));
            }
            catch (ArgumentException ex)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Ongeldige selectie", detail: ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "Declaratie niet gevonden", detail: ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Indienen niet mogelijk", detail: ex.Message);
            }
        }
    }
}
