using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.Enums;
using Server.Services.Interfaces;

namespace Server.Controllers
{
    /// <summary>Prescriptions in the patient portal (PAT-02a).</summary>
    [Route("api/prescriptions")]
    public class PrescriptionsController(IPrescriptionService service) : BaseApiController
    {
        /// <summary>
        /// One page of the prescriptions of the logged in patient, newest first unless another sort is chosen.
        /// Old ones are never left out (AC-PAT-02a_2).
        /// </summary>
        /// <response code="200">One page of prescriptions, possibly empty.</response>
        /// <param name="query">Search term, sort column and paging.</param>
        /// <param name="status">Only running or only ended prescriptions; leave out for all of them.</param>
        /// <param name="cancellationToken">Cancels the request when the client disconnects.</param>
        /// <response code="400">Invalid page, page size, search term or status.</response>
        /// <response code="401">The user is not logged in.</response>
        /// <response code="403">Only a patient can see their own prescriptions.</response>
        [RequiresFeature(Feature.Prescriptions)]
        [HttpGet("mine")]
        [Authorize(Roles = nameof(UserRole.Patient))]
        [ProducesResponseType<PagedResult<PrescriptionDTO>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PagedResult<PrescriptionDTO>>> GetMine([FromQuery] PagedQuery query,
            [FromQuery] PrescriptionStatus? status, CancellationToken cancellationToken)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            return Ok(await service.GetOwnAsync(userId, query, status, cancellationToken));
        }
    }
}
