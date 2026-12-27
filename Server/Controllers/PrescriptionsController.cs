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
        /// <response code="400">Invalid page, page size or search term.</response>
        /// <response code="401">The user is not logged in.</response>
        /// <response code="403">Only a patient can see their own prescriptions.</response>
        [RequiresFeature(Feature.Prescriptions)]
        [HttpGet("mine")]
        [Authorize(Roles = nameof(UserRole.Patient))]
        [ProducesResponseType<PagedResult<PrescriptionDTO>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PagedResult<PrescriptionDTO>>> GetMine([FromQuery] PagedQuery query,
            CancellationToken cancellationToken)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            return Ok(await service.GetOwnAsync(userId, query, cancellationToken));
        }
    }
}
