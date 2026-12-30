using Microsoft.AspNetCore.Mvc;
using Server.Authorization;
using Server.Extensions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Server.Models.DTO.Responses;

namespace Server.Controllers
{
    /// <summary>
    /// Manages planning, schedules, and search endpoints for patients, specialists, and treatment codes.
    /// </summary>
    /// <param name="service">The planning service used for business logic operations.</param>
    [RequiresFeature(Feature.AppointmentPlanning)]
    [Route("api/[controller]")]
    [ApiController]
    public class PlanningController(IPlanningService service) : BaseApiController
    {
        /// <summary>
        /// Retrieves a list of all patients formatted for planning purposes.
        /// </summary>
        /// <returns>A list of <see cref="PlanningResponseDTO"/> representing the patients.</returns>
        /// <response code="200">Returns the list of patients.</response>
        [HttpGet("search/patients")]
        [AuthorizeRoles(UserRole.Specialist)]
        public async Task<ActionResult<List<PlanningResponseDTO>>> SearchPatients()
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            return Ok(await service.GetPatientsAsync());
        }

        /// <summary>
        /// Retrieves treatment codes associated with a specific specialist or specialism.
        /// </summary>
        /// <param name="specialism">The name or code of the specialism.</param>
        /// <returns>A list of matching <see cref="TreatmentCode"/> entities.</returns>
        /// <response code="200">Returns the list of treatment codes.</response>
        [HttpGet("treatmentcodes")]
        [AuthorizeRoles(UserRole.Specialist)]
        public async Task<ActionResult<List<TreatmentCode>>> GetTreatmentCodesBySpecialist([FromQuery] string? specialism)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (User.IsInRole(UserRole.Specialist.ToString()))
            {
                var specialist = await service.GetSpecialismByUserId(userId);

                if (specialist == null)
                    return NotFound("Geen specialist gevonden voor deze gebruiker.");

                specialism = specialist.Specialism.ToString();
            }
            else
            {
                // Voor bijvoorbeeld een huisarts is een specialisme verplicht.
                if (string.IsNullOrWhiteSpace(specialism))
                    return BadRequest("Een specialisme is verplicht.");
            }

            return Ok(await service.GetCodesBySpecialist(specialism));
        }

        /// <summary>
        /// Retrieves specialists associated with a specific medical specialism.
        /// </summary>
        /// <param name="specialism">The name or code of the specialism.</param>
        /// <returns>A list of <see cref="PlanningResponseDTO"/> representing the specialists.</returns>
        /// <response code="200">Returns the list of specialists.</response>
        [RequiresFeature(Feature.SpecialistSchedules)]
        [HttpGet("search/specialists")]
        [AuthorizeRoles(UserRole.Specialist, UserRole.Ziekenhuismedewerker)]
        public async Task<ActionResult<List<PlanningResponseDTO>>> GetSpecialistsBySpecialism([FromQuery] string specialism)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            return Ok(await service.GetSpecialistsBySpecialism(specialism));
        }

        /// <summary>
        /// Retrieves unavailable time intervals for a specialist within an inclusive date range.
        /// Private calendar details are not returned.
        /// </summary>
        /// <param name="specialistId">The ID of the specialist.</param>
        /// <param name="startDate">The first date to include.</param>
        /// <param name="endDate">The last date to include.</param>
        /// <returns>Unavailable appointment and calendar intervals.</returns>
        /// <response code="200">Returns the unavailable intervals, or an empty list.</response>
        /// <response code="400">The specialist ID or date range is invalid.</response>
        /// <response code="404">The specialist does not exist.</response>
        [RequiresFeature(Feature.SpecialistSchedules)]
        [HttpGet("schedule/specialist/{specialistId:int}")]
        [AuthorizeRoles(UserRole.Ziekenhuismedewerker)]
        [ProducesResponseType(typeof(List<SpecialistScheduleResponseDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<List<SpecialistScheduleResponseDTO>>> GetSpecialistSchedule(
            [FromRoute] int specialistId,
            [FromQuery, BindRequired] DateOnly startDate,
            [FromQuery, BindRequired] DateOnly endDate)
        {
            if (!User.TryGetUserId(out _))
                return Unauthorized();

            if (specialistId <= 0 || endDate < startDate || endDate == DateOnly.MaxValue)
                return BadRequest("Een geldige specialist en periode zijn verplicht.");

            if (endDate.DayNumber - startDate.DayNumber > 62)
                return BadRequest("De periode mag maximaal twee maanden zijn.");

            if (!await service.SpecialistExistsAsync(specialistId))
                return NotFound("Specialist niet gevonden.");

            var start = startDate.ToDateTime(TimeOnly.MinValue);
            var end = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var schedule = await service.GetSpecialistScheduleAsync(specialistId, start, end);
            return Ok(schedule);
        }
    }
}