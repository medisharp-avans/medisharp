using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Services.InterFaces;
using Server.Models.DTO.Responses;
using Server.Models.DTO.Common;


namespace Server.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class DossierController(IDossierService service) : ControllerBase
    {
        // GET: api/<DossierController>
        [HttpGet("researchresults")]
        public async Task<ActionResult<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsForPatient(PagedQuery query)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            return Ok(await service.GetResearchResultPatient(query, userId));          
        }
    }
}
