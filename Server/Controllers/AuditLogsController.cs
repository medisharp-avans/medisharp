using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Controllers
{
    /// <summary>
    /// The audit trail (PRI-02): who viewed, added, changed or deleted which data, and when.
    /// Only for the system administrator (AC-PRI-02_4). There is deliberately no endpoint to change
    /// or delete a line (AC-PRI-02_2).
    /// </summary>
    /// <param name="service">The audit service, which also logs every view of the audit trail.</param>
    [ApiController]
    [RequiresFeature(Feature.AuditTrail)]
    [Route("api/auditlogs")]
    [Authorize(Roles = nameof(UserRole.Systeembeheerder))]
    public class AuditLogsController(IAuditService service) : ControllerBase
    {
        /// <summary>Searches the audit trail, newest first. The search itself is logged too (AC-PRI-02_3).</summary>
        /// <param name="query">Optional filters and the page.</param>
        /// <response code="200">One page of lines.</response>
        /// <response code="400">Invalid filters, for example a start date after the end date.</response>
        /// <response code="401">Not logged in.</response>
        /// <response code="403">Logged in, but not as system administrator.</response>
        [HttpGet]
        [ProducesResponseType<AuditLogPageResponseDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<AuditLogPageResponseDTO>> Get([FromQuery] AuditLogQueryDTO query)
        {
            return Ok(await service.GetLogsAsync(query));
        }
    }
}
