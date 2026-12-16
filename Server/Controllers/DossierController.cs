using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Services.InterFaces;

namespace Server.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class DossierController(IDossierService service) : ControllerBase
    {
        // GET: api/dossier/researchresults
        [HttpGet("researchresults")]
        public async Task<ActionResult<PagedResult<ResearchResultOverviewResponseDTO>>> GetResearchResultsForPatient(
            [FromQuery] PagedQuery query)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            var result = await service.GetResearchResultPatient(query, userId);
            return Ok(result);
        }
    }
}