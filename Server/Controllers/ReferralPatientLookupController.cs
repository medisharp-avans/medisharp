using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Controllers;

/// <summary>Prefills the referral form for an authenticated general practitioner.</summary>
[ApiController]
[Route("api/referrals/patient-lookup")]
[Authorize(Roles = nameof(UserRole.Huisarts))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ReferralPatientLookupController(IReferralIntakeService referrals) : ControllerBase
{
    /// <summary>Returns a page of patients whose surname starts with the submitted text.</summary>
    /// <remarks>The surname is supplied in the POST body. An empty list lets the GP enter a new patient.</remarks>
    [HttpPost]
    [ProducesResponseType<IReadOnlyList<ReferralPatientResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<ReferralPatientResponse>>> Find(
        PatientLookupRequest request, CancellationToken cancellationToken)
    {
        return Ok(await referrals.FindPatientsByLastNameAsync(request.LastName, request.Offset, cancellationToken));
    }
}
