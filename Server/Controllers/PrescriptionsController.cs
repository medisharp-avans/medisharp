using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Controllers
{
    /// <summary>Prescriptions in the patient portal (PAT-02a).</summary>
    [Route("api/prescriptions")]
    public class PrescriptionsController(IPrescriptionService service) : BaseApiController
    {
        /// <summary>The prescriptions of the logged in patient, newest first. Old ones are never left out (AC-PAT-02a_2).</summary>
        /// <response code="200">The prescriptions, possibly an empty list.</response>
        /// <response code="401">The user is not logged in.</response>
        /// <response code="403">Only a patient can see their own prescriptions.</response>
        [RequiresFeature(Feature.Prescriptions)]
        [HttpGet("mine")]
        [Authorize(Roles = nameof(UserRole.Patient))]
        [ProducesResponseType<IReadOnlyList<PrescriptionDTO>>(StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<PrescriptionDTO>>> GetMine(CancellationToken cancellationToken)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            return Ok(await service.GetOwnAsync(userId, cancellationToken));
        }
    }
}
