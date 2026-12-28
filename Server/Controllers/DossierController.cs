using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Server.Authorization;
using Server.Extensions;
using Server.Models.DTO.Responses;
using System.Security.Claims;

namespace Server.Controllers
{
    /// <summary>
    /// API endpoints for accessing and updating a patient's medical dossier.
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
        /// <param name="status">Optional status filter applied to research results.</param>
        /// <returns>
        /// A <see cref="PagedResult{T}"/> containing <see cref="ResearchResultOverviewResponseDTO"/> items when authorized.
        /// </returns>
        /// <response code="200">Returns the paged list of research results for the patient or the general practitioner's patients.</response>
        /// <response code="401">The user is not authenticated or the user ID claim could not be resolved.</response>
        /// <response code="403">The user is not authorized as a patient or general practitioner, or the required feature is disabled.</response>
        /// <response code="404">No patient or general practitioner profile was found for the authenticated user.</response>
        // GET: api/dossier/researchresults
        [HttpGet("researchresults")]
        [AuthorizeRoles(UserRole.Patient, UserRole.Huisarts, UserRole.Specialist)]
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
        /// Downloads an attachment belonging to a research result of the authenticated patient or general practitioner.
        /// </summary>
        /// <param name="attachmentId">The unique identifier of the attachment.</param>
        /// <param name="cancellationToken">Cancellation token for the request.</param>
        /// <returns>The requested file stream when authorized and found.</returns>
        /// <response code="200">Returns the attachment file.</response>
        /// <response code="401">The user is not authenticated or the user ID claim could not be resolved.</response>
        /// <response code="403">The user is not authorized or the attachment does not belong to the patient or assigned GP.</response>
        /// <response code="404">The attachment or underlying file was not found.</response>
        [HttpGet("attachments/{attachmentId:guid}/download")]
        [AuthorizeRoles(UserRole.Patient, UserRole.Huisarts, UserRole.Specialist)]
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

        /// <summary>
        /// Creates a new research result, optionally with attachments, for the authenticated specialist.
        /// </summary>
        /// <param name="dto">The form payload containing the research result details and optional attachments.</param>
        /// <param name="cancellationToken">Cancellation token for the request.</param>
        /// <returns>
        /// An <see cref="ActionResult{T}"/> containing the newly created research result when valid and authorized.
        /// </returns>
        /// <response code="200">Returns the newly created research result.</response>
        /// <response code="400">The request payload, business rules, attachments, or database persistence failed validation.</response>
        /// <response code="401">The user is not authenticated or the user ID claim could not be resolved.</response>
        /// <response code="403">The user is not authorized as a specialist or the required feature is disabled.</response>
        /// <response code="404">The referenced patient or specialist profile was not found.</response>
        [HttpPost("researchresults")]
        [AuthorizeRoles(UserRole.Specialist)]
        [RequiresFeature(Feature.MedicalResults)]
        public async Task<ActionResult<ResearchResultOverviewResponseDTO>> CreateResearchResult(
            [FromForm] CreateResearchResultsRequestDTO dto,
            CancellationToken cancellationToken)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            try
            {
                var created = await service.CreateResearchResultWithAttachment(dto, userId, cancellationToken);
                return Ok(created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (DbUpdateException ex)
            {
                return BadRequest(ex.InnerException?.Message ?? ex.Message);
            }
        }

        /// <summary>
        /// Updates an existing draft research result created by the authenticated specialist,
        /// supporting partial updates and adding or removing attachments.
        /// </summary>
        /// <param name="id">The unique identifier of the research result to update.</param>
        /// <param name="dto">The form payload containing optional updated fields and attachment changes.</param>
        /// <param name="cancellationToken">Cancellation token for the request.</param>
        /// <returns>
        /// An <see cref="ActionResult{T}"/> containing the updated research result.
        /// </returns>
        /// <response code="200">Returns the updated research result.</response>
        /// <response code="400">The request payload, business rules, attachments, final status lock, or database persistence failed validation.</response>
        /// <response code="401">The user is not authenticated or the user ID claim could not be resolved.</response>
        /// <response code="403">The user is not authorized as a specialist, the required feature is disabled, or the user does not own the research result.</response>
        /// <response code="404">The research result or specialist profile was not found.</response>
        [HttpPut("researchresults/{id:int}")]
        [AuthorizeRoles(UserRole.Specialist)]
        [RequiresFeature(Feature.MedicalResults)]
        public async Task<ActionResult<ResearchResultOverviewResponseDTO>> UpdateResearchResult(
            int id,
            [FromForm] UpdateResearchResultRequestDTO dto,
            CancellationToken cancellationToken)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            try
            {
                var updated = await service.UpdateResearchResultWithAttachments(id, dto, userId, cancellationToken);
                return Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Forbid(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (DbUpdateException ex)
            {
                return BadRequest(ex.InnerException?.Message ?? ex.Message);
            }
        }

        /// <summary>
        /// Deletes an existing draft research result and its attachments created by the authenticated specialist.
        /// </summary>
        /// <param name="id">The unique identifier of the research result to delete.</param>
        /// <param name="cancellationToken">Cancellation token for the request.</param>
        /// <returns>
        /// A <see cref="NoContentResult"/> when the draft research result is deleted.
        /// </returns>
        /// <response code="204">The draft research result and its attachments were deleted.</response>
        /// <response code="400">The research result is finalized and can no longer be deleted, or database persistence failed.</response>
        /// <response code="401">The user is not authenticated or the user ID claim could not be resolved.</response>
        /// <response code="403">The user is not authorized as a specialist, the required feature is disabled, or the user does not own the research result.</response>
        /// <response code="404">The research result or specialist profile was not found.</response>
        [HttpDelete("researchresults/{id:int}")]
        [AuthorizeRoles(UserRole.Specialist)]
        [RequiresFeature(Feature.MedicalResults)]
        public async Task<IActionResult> DeleteResearchResult(
            int id,
            CancellationToken cancellationToken)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            try
            {
                await service.DeleteResearchResultAsync(id, userId, cancellationToken);
                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Forbid(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (DbUpdateException ex)
            {
                return BadRequest(ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}