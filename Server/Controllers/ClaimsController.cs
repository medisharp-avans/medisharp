using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.DTO.Common;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Models.Enums.Claims_and_invoices;
using Server.Services.InterFaces;
using System.Security.Cryptography;

namespace Server.Controllers
{
    /// <summary>
    /// Claims (declaraties) for the hospital administration (user story DEC-01).
    /// </summary>
    [Route("api/[controller]")]
    [Authorize(Roles = nameof(UserRole.Administratiemedewerker))]
    public class ClaimsController(IClaimService _service) : BaseApiController
    {
        /// <summary>
        /// Retrieves one page of the claims overview, with optional search, status filter and sort.
        /// SortBy: Id, Patient, EncryptedPolicyNumber, Status, LineCount, TotalAmount, ReviewedBy, CreatedAt or LastModifiedAt.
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

        /// <summary>
        /// Retrieves one claim with all its claim lines.
        /// </summary>
        /// <param name="id">The claim number.</param>
        /// <response code="200">Returns the claim details.</response>
        /// <response code="404">The claim does not exist.</response>
        [HttpGet("{id:int}")]
        [ProducesResponseType(typeof(ClaimDetailsDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ClaimDetailsDTO>> GetDetails(int id)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            var claim = await _service.GetDetailsAsync(id);

            if (claim is null)
                return NotFound();

            return Ok(claim);
        }

        /// <summary>Counts all claims that still need to be reviewed, for the notice above the overview.</summary>
        /// <response code="200">Returns the number of claims with status ToReview.</response>
        [HttpGet("to-review-count")]
        [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
        public async Task<ActionResult<int>> GetToReviewCount()
        {
            return Ok(await _service.CountToReviewAsync());
        }

        [HttpPut("lines/{claimLineId:int}/update-amount")]
        public async Task<ActionResult> UpdateSubmittedAmount(int claimLineId, [FromBody] decimal amount)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest();

            try
            {
                await _service.UpdateClaimLineAmount(claimLineId, userId, amount);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Forbid();
            }
        }

        /// <summary>
        /// Updates the status of a claim when the requested status is allowed in the review workflow.
        /// </summary>
        /// <param name="claimId">The ID of the claim to update.</param>
        /// <param name="status">The requested claim status.</param>
        /// <returns>
        /// No content when the status is successfully updated; otherwise, an appropriate HTTP error response.
        /// </returns>
        /// <response code="204">The claim status was successfully updated.</response>
        /// <response code="400">The request contains invalid data or an unsupported claim status.</response>
        /// <response code="401">The user is not authenticated.</response>
        /// <response code="403">The user is not associated with a hospital employee.</response>
        /// <response code="404">The claim does not exist.</response>
        /// <response code="409">The claim cannot be updated in its current state, or already has the requested status.</response>
        [HttpPut("{claimId:int}/status")]
        public async Task<ActionResult> UpdateClaimStatus(int claimId, [FromBody] UpdateClaimStatusRequestDTO status)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest();

            try
            {
                await _service.UpdateClaimStatus(claimId, userId, status);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Forbid();
            }
            catch (CryptographicException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
