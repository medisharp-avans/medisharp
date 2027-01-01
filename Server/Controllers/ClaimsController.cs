using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using Server.Authorization;
using Server.Extensions;
using Server.Services.Interfaces;
using Server.Services.Interfaces.Claims;

namespace Server.Controllers
{
    /// <summary>
    /// Claims (declaraties) for the hospital administration.
    /// </summary>
    [Route("api/[controller]")]
    // Only the hospital administration handles claims.
    [RequiresFeature(Feature.Claims)]
    [AuthorizeRoles(UserRole.Administratiemedewerker)]
    public class ClaimsController(IClaimService _service) : BaseApiController
    {
        /// <summary>
        /// Retrieves one page of the claims overview, with optional search, status filter and sort.
        /// SortBy: Id, Patient, PolicyNumber, Status, Outcome, LineCount, TotalAmount, ReviewedBy, CreatedAt or LastModifiedAt.
        /// Without a known sort column the claims are ordered on claim number.
        /// </summary>
        /// <param name="query">Search term, sort column and direction, page and page size.</param>
        /// <param name="status">Only claims with this status; all claims when empty.</param>
        /// <param name="outcome">Only claims with this outcome (FullyReimbursed, PartiallyReimbursed, Rejected or ActionRequired); all claims when empty.</param>
        /// <response code="200">Returns one page of the claims overview.</response>
        /// <response code="400">Invalid search or paging values.</response>
        [HttpGet]
        [ProducesResponseType(typeof(PagedResult<ClaimOverviewDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PagedResult<ClaimOverviewDTO>>> GetOverview(
            [FromQuery] PagedQuery query,
            [FromQuery] ClaimStatus? status = null,
            [FromQuery] ClaimOutcome? outcome = null)
        {
            return Ok(await _service.GetOverviewPageAsync(query, status, outcome));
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

        /// <summary>
        /// The most claims one batch may hold, so the client can explain a too big selection
        /// before it is sent. SubmitBatch refuses a bigger batch anyway.
        /// </summary>
        /// <response code="200">Returns the maximum number of claims per batch.</response>
        [RequiresFeature(Feature.ClaimsSubmit)]
        [HttpGet("batches/max-size")]
        [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
        public ActionResult<int> GetMaxBatchSize()
        {
            return Ok(ClaimSubmissionRules.MaxClaimsPerBatch);
        }

        /// <summary>
        /// Submits the selected claims to the insurer as one batch. Each line is sent with the fixed price of its
        /// treatment code. When one claim cannot be sent, the whole batch is refused and nothing changes.
        /// </summary>
        /// <param name="request">The ids of the selected claims.</param>
        /// <response code="200">The new batch and exactly what was sent to the insurer.</response>
        /// <response code="400">No claims selected, or more than the maximum per batch.</response>
        /// <response code="401">Not logged in.</response>
        /// <response code="404">A selected claim does not exist.</response>
        /// <response code="409">A selected claim is not ready to send, was already submitted or has no treatments.</response>
        [RequiresFeature(Feature.ClaimsSubmit)]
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

            // ArgumentException (400), KeyNotFoundException (404) and InvalidOperationException (409) are handled by ApiExceptionHandler.
            return Ok(await _service.SubmitBatchAsync(request.ClaimIds, userId));
        }

        /// <summary>
        /// Sends a processed claim to the insurer again with a corrected policy number. Only possible for
        /// claims with a line rejected because of the policy number that was not sent again before.
        /// </summary>
        /// <param name="claimId">The claim number.</param>
        /// <param name="request">The corrected policy number.</param>
        /// <response code="204">The claim is submitted again.</response>
        /// <response code="400">The policy number is empty or equal to the rejected one.</response>
        /// <response code="404">The claim does not exist.</response>
        /// <response code="409">The claim is not processed or cannot be corrected (rejected for another reason, or sent again before).</response>
        [RequiresFeature(Feature.ClaimsSubmit)]
        [HttpPost("{claimId:int}/resubmit")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<ActionResult> Resubmit(int claimId, ResubmitClaimRequestDTO request)
        {
            // ArgumentException (400), KeyNotFoundException (404) and InvalidOperationException (409) are handled by ApiExceptionHandler.
            await _service.ResubmitAsync(claimId, request.PolicyNumber);
            return NoContent();
        }

        /// <summary>
        /// Takes a processed claim that was not (fully) reimbursed out of the automatic flow, to handle it by hand.
        /// </summary>
        /// <param name="claimId">The claim number.</param>
        /// <response code="204">The claim is now handled manually.</response>
        /// <response code="404">The claim does not exist.</response>
        /// <response code="409">The claim is not processed, or everything was reimbursed.</response>
        [HttpPost("{claimId:int}/handle-manually")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<ActionResult> HandleManually(int claimId)
        {
            await _service.HandleManuallyAsync(claimId);
            return NoContent();
        }

        /// <summary>Prepares a patient invoice after the administration confirms a zero reimbursement.</summary>
        /// <response code="204">The draft invoice is ready.</response>
        /// <response code="404">The claim line does not exist or patient invoicing is disabled.</response>
        /// <response code="409">The insurer's outcome is ineligible or the confirmed amount has changed.</response>
        [RequiresFeature(Feature.PatientInvoicing)]
        [HttpPost("lines/{claimLineId:int}/prepare-patient-invoice")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult> PreparePatientInvoice(
            int claimLineId,
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] decimal? confirmedAmount)
        {
            await _service.PreparePatientInvoiceForRejectedLineAsync(claimLineId, confirmedAmount);
            return NoContent();
        }

        /// <summary>
        /// Updates the submitted amount for a specific claim line.
        /// </summary>
        /// <param name="claimLineId">The ID of the claim line to update.</param>
        /// <param name="amount">The new submitted amount in the request body.</param>
        /// <returns>
        /// <c>204 No Content</c> when updated; <c>400 Bad Request</c> for invalid input;
        /// <c>401 Unauthorized</c> when the user ID cannot be resolved; <c>403 Forbidden</c> when the user is not authorized;
        /// <c>404 Not Found</c> when the claim line does not exist; or <c>409 Conflict</c> when the claim state does not allow the change.
        /// </returns>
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
                var user = await _service.UpdateClaimStatus(claimId, userId, status);
                return Ok(user);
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
            catch (DbUpdateException)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "De wijziging kon niet worden opgeslagen in de database.");
            }
        }
    }
}
