using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.DTO.Responses;

namespace Server.Controllers
{
    /// <summary>
    /// API endpoints for accessing a patient's medical dossier.
    /// </summary>
    [Route("api/[controller]")]
    [Authorize]
    [RequiresFeature(Feature.MedicalFile)]
    [ApiController]
    public class DossierController(IDossierService service) : ControllerBase
    {
        /// <summary>
        /// Retrieves a paged overview of research results for the authenticated patient or general practitioner.
        /// </summary>
        /// <param name="query">Pagination, search term, and sorting parameters for the research results.</param>
        /// <param name="status">Status to filter research results by</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing <see cref="ResearchResultOverviewResponseDTO"/> items when authorized.
        /// </returns>
        /// <response code="200">Returns the paged list of research results for the patient or the general practitioner's patients.</response>
        /// <response code="401">The user is not authenticated or the user ID claim could not be resolved.</response>
        /// <response code="403">The user is not authorized as a patient or general practitioner, or the required feature is disabled.</response>
        /// <response code="404">No patient or general practitioner profile was found for the authenticated user.</response>
        // GET: api/dossier/researchresults
        [HttpGet("researchresults")]
        [Authorize(Roles = nameof(UserRole.Patient) + "," + nameof(UserRole.Huisarts))]
        [RequiresFeature(Feature.MedicalResults)]
        public async Task<ActionResult<PagedResult<ResearchResultOverviewResponseDTO>>> GetResearchResults(
            [FromQuery] PagedQuery query,
            [FromQuery] ResearchResultStatus? status)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            var result = await service.GetResearchResult(query, userId, status);
            return Ok(result);
        }

        /// <summary>
        /// Downloads an attachment belonging to a research result of the authenticated patient.
        /// </summary>
        /// <param name="attachmentId">The unique identifier of the attachment.</param>
        /// <param name="cancellationToken">Cancellation token for the request.</param>
        /// <returns>The requested file stream when authorized and found.</returns>
        /// <response code="200">Returns the attachment file.</response>
        /// <response code="401">The user is not authenticated or the user ID claim could not be resolved.</response>
        /// <response code="403">The user is not authorized or the attachment does not belong to the patient.</response>
        /// <response code="404">The attachment or underlying file was not found.</response>
        [HttpGet("attachments/{attachmentId:guid}/download")]
        [Authorize(Roles = nameof(UserRole.Patient) + "," + nameof(UserRole.Huisarts))]
        [RequiresFeature(Feature.MedicalResults)]
        public async Task<IActionResult> DownloadAttachment(Guid attachmentId, CancellationToken cancellationToken)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            var download = await service.GetAttachmentDownloadAsync(attachmentId, userId, cancellationToken);
            if (download is null)
                return NotFound();

            return File(download.Value.Content, download.Value.ContentType, download.Value.FileName);
        }
    }
}
