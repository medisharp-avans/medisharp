
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Exceptions;
using Server.Extensions;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Controllers
{
    /// <summary>
    /// Provides HTTP endpoints for creating and managing appointments.
    /// </summary>
    /// <param name="service">The appointment service used to handle appointment-related business logic.</param>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AppointmentsController(IAppointmentService service) : ControllerBase
    {
        /// <summary>Lists automatically scheduled referrals that exceeded the three-week target.</summary>
        [HttpGet("overdue-referrals")]
        [Authorize(Roles = nameof(UserRole.Ziekenhuismedewerker))]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType<OverdueReferralAppointmentsPageDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<OverdueReferralAppointmentsPageDTO>> GetOverdueReferrals(
            CancellationToken cancellationToken, [FromQuery, Range(1, int.MaxValue / 25)] int page = 1) =>
            Ok(await service.GetOverdueReferralAppointmentsAsync(page, cancellationToken));

        /// <summary>
        /// Creates an appointment automatically by finding an available specialist and time slot.
        /// Specialists are automatically assigned as the preferred specialist, while other authorized
        /// users must provide a specialism.
        /// </summary>
        /// <param name="dto">The request containing the patient, appointment preferences and specialism.</param>
        /// <returns>The created appointment.</returns>
        /// <response code="200">The appointment was successfully created.</response>
        /// <response code="400">The request is invalid or a required specialism is missing.</response>
        /// <response code="401">The authenticated user could not be identified.</response>
        /// <response code="404">The requested patient or specialist could not be found.</response>
        /// <response code="409">No suitable appointment time slot is available.</response>
        [HttpPost("automatic")]
        [Authorize(Roles = nameof(UserRole.Huisarts))]
        public async Task<ActionResult<AppointmentResponseDTO>> PostAutomaticAppointment(AppointmentAutomaticRequestDTO dto)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var a = await service.CreateAutomaticAppointment(dto);
                return Ok(new AppointmentResponseDTO(
                    a.Id, a.PatientId, a.SpecialistId, a.ReferralId, a.StartTime, a.EndTime, a.Status));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (SlotUnavailableException ex)
            {
                return Conflict(ex.Message);
            }
        }

        /// <summary>
        /// Creates a manual appointment for the authenticated specialist and automatically
        /// creates the associated referral.
        /// The specialist and specialism are retrieved from the authenticated user's account.
        /// </summary>
        /// <param name="dto">The request containing the patient, start time and referral details.</param>
        /// <returns>The created appointment, including its associated referral information.</returns>
        /// <response code="200">The appointment and associated referral were successfully created.</response>
        /// <response code="400">The request is invalid or contains an invalid appointment time.</response>
        /// <response code="401">The authenticated user could not be identified.</response>
        /// <response code="404">The patient or specialist could not be found.</response>
        /// <response code="409">The requested time slot is unavailable.</response>
        [HttpPost("manual")]
        [Authorize(Roles = nameof(UserRole.Specialist))]
        public async Task<ActionResult<AppointmentResponseDTO>> PostManualAppointment(CreateAppointmentWithReferralRequestDTO dto)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var specialist = await service.GetSpecialistByUserIdAsync(userId);

                if (specialist == null)
                    return NotFound("De specialist bestaat niet.");

                dto.SpecialistId = specialist.Id;
                dto.Specialism = specialist.Specialism;

                var a = await service.CreateManualAppointment(dto);
                return Ok(new AppointmentResponseDTO(
                    a.Id, a.PatientId, a.SpecialistId, a.ReferralId, a.StartTime, a.EndTime, a.Status));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (SlotUnavailableException ex)
            {
                return Conflict(ex.Message);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
