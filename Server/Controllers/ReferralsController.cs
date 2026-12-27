using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Authorization;
using Server.Extensions;
using Server.Services;
using Server.Services.Interfaces;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;

namespace Server.Controllers;

/// <summary>Handles referral intake, lookups and the open referral queue.</summary>
[ApiController]
[RequiresFeature(Feature.Referrals)]
[Route("api/referrals")]
public class ReferralsController(IReferralIntakeService service) : ControllerBase
{
    /// <summary>Creates an open referral and uses the patient registered under the same BSN.</summary>
    [HttpPost]
    [AuthorizeRoles(UserRole.Huisarts)]
    [ProducesResponseType<CreatedReferralDTO>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreatedReferralDTO>> Create(CreateReferralIntakeDTO request, CancellationToken cancellationToken)
    {
        if (UserId is not int userId) return Forbid();
        return CreateResponse(await service.CreateAsync(request, userId, cancellationToken));
    }

    /// <summary>Creates an open referral with optional PDF, JPEG or PNG files.</summary>
    [HttpPost("with-attachments")]
    [AuthorizeRoles(UserRole.Huisarts)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(28 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 28 * 1024 * 1024)]
    [ProducesResponseType<CreatedReferralDTO>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<CreatedReferralDTO>> CreateWithAttachments([FromForm] string referral,
        [FromForm] List<IFormFile> attachments, CancellationToken cancellationToken)
    {
        if (UserId is not int userId) return Forbid();

        CreateReferralIntakeDTO? request;
        try { request = JsonSerializer.Deserialize<CreateReferralIntakeDTO>(referral, JsonSerializerOptions.Web); }
        catch (JsonException) { request = null; }
        if (request is null)
        {
            ModelState.AddModelError(nameof(referral), "Ongeldige verwijzingsgegevens.");
            return ValidationProblem(ModelState);
        }

        return CreateResponse(await service.CreateWithAttachmentsAsync(request, userId, attachments, cancellationToken));
    }

    /// <summary>
    /// Returns a page of open referrals, oldest first unless a sort column is given. GPs see their own referrals.
    /// <see cref="PagedQuery.SortBy"/> accepts Specialism, TreatmentCode, Patient, Bsn, Urgency and CreatedAt.
    /// </summary>
    /// <param name="query">Search, sort and page.</param>
    /// <param name="urgency">Only referrals with this urgency.</param>
    [HttpGet("open")]
    [AuthorizeRoles(UserRole.Huisarts, UserRole.Ziekenhuismedewerker)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<PagedResult<ReferralListItemDTO>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<ReferralListItemDTO>>> GetOpen(
        [FromQuery] PagedQuery query, CancellationToken cancellationToken, [FromQuery] ReferralUrgency? urgency = null)
    {
        var ownerUserId = User.IsInRole(nameof(UserRole.Ziekenhuismedewerker)) ? null : UserId;
        if (!User.IsInRole(nameof(UserRole.Ziekenhuismedewerker)) && ownerUserId is null) return Forbid();
        return Ok(await service.GetOpenReferralsAsync(query, urgency, ownerUserId, cancellationToken));
    }

    /// <summary>Finds up to five patients of the signed-in GP by name.</summary>
    [HttpPost("patient-lookup")]
    [AuthorizeRoles(UserRole.Huisarts)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<ReferralPatientSearchDTO>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ReferralPatientSearchDTO>> FindPatients(PatientLookupDTO request,
        CancellationToken cancellationToken)
    {
        if (UserId is not int userId) return Forbid();
        return Ok(await service.FindPatientsByNameAsync(request.Query, userId, cancellationToken));
    }

    /// <summary>Returns the medication and allergy choices stored in the catalogue.</summary>
    [HttpGet("options")]
    [AuthorizeRoles(UserRole.Huisarts)]
    public async Task<ActionResult<ReferralOptionsDTO>> GetOptions(CancellationToken cancellationToken) =>
        Ok(await service.GetOptionsAsync(cancellationToken));

    /// <summary>Lists the specialists that a GP can select for the chosen specialism.</summary>
    [HttpGet("specialists")]
    [Authorize(Roles = nameof(UserRole.Huisarts))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<IReadOnlyList<SpecialistOptionDTO>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<SpecialistOptionDTO>>> GetSpecialists(
        [FromQuery, Required(ErrorMessage = "Kies een specialisme")] Specialism? specialism,
        CancellationToken cancellationToken) =>
        Ok(await service.GetSpecialistOptionsAsync(specialism!.Value, cancellationToken));

    /// <summary>Lists the specialisms in the treatment catalogue.</summary>
    [HttpGet("/api/treatments/specialties")]
    [AuthorizeRoles(UserRole.Huisarts)]
    public async Task<ActionResult<IReadOnlyList<string>>> GetSpecialisms(CancellationToken cancellationToken) =>
        Ok(await service.GetSpecialismsAsync(cancellationToken));

    /// <summary>Lists treatment codes for the selected specialism.</summary>
    [HttpGet("/api/treatments")]
    [AuthorizeRoles(UserRole.Huisarts)]
    public async Task<ActionResult<IReadOnlyList<TreatmentCodeDTO>>> GetTreatments(
        [FromQuery, Required(ErrorMessage = "Kies een specialisme"), StringLength(100)] string specialism,
        CancellationToken cancellationToken) =>
        Ok(await service.GetTreatmentsAsync(specialism, cancellationToken));

    private int? UserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private ActionResult<CreatedReferralDTO> CreateResponse(CreateReferralResult result)
    {
        if (result.MissingGeneralPractitioner) return Forbid();
        if (result.PatientDetailsMismatch)
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: "Het BSN hoort bij een patiënt met andere gegevens.");
        if (result.Errors.Count > 0)
            return BadRequest(new ValidationProblemDetails(result.Errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Controleer de ingevulde gegevens"
            });

        return StatusCode(StatusCodes.Status201Created, result.Referral);
    }
}
