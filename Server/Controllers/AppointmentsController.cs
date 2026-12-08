using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Exceptions;
using Server.Extensions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Services.InterFaces;
using System.ComponentModel.DataAnnotations;

namespace Server.Controllers
{
    /// <summary>
    /// Provides HTTP endpoints for creating and managing appointments.
    /// </summary>
    /// <param name="service">The appointment service used to handle appointment-related business logic.</param>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AppointmentsController(IAppointmentService service) : BaseApiController
    {
        /// <summary>
        /// Retrieves all appointments belonging to the authenticated specialist on the specified date.
        /// </summary>
        /// <param name="date">The date for which appointments must be retrieved.</param>
        /// <returns>All appointments belonging to the authenticated specialist on the specified date.</returns>
        /// <response code="200">The appointments were successfully retrieved.</response>
        /// <response code="400">The required date is missing or invalid.</response>
        /// <response code="401">The authenticated user could not be identified.</response>
        /// <response code="404">The specialist could not be found.</response>
        [HttpGet("today")]
        [Authorize(Roles = nameof(UserRole.Specialist))]
        public async Task<ActionResult<IEnumerable<AppointmentResponseDTO>>> GetAppointments(
            [FromQuery, Required] DateOnly? date)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var appointments = await service.GetAppointmentsForSpecialistAsync(userId, date!.Value);

                return Ok(appointments.Select(a => new AppointmentResponseDTO(
                    a.Id,
                    a.PatientId,
                    a.Patient.User.FullName,
                    a.SpecialistId,
                    a.ReferralId,
                    a.StartTime,
                    a.EndTime,
                    a.Status)));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
        }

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
                    a.Id, a.PatientId, null, a.SpecialistId, a.ReferralId, a.StartTime, a.EndTime, a.Status));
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
                    a.Id, a.PatientId, null, a.SpecialistId, a.ReferralId, a.StartTime, a.EndTime, a.Status));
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

        /// <summary>
        /// Updates the status of an existing appointment.
        /// When an appointment is marked as completed, a claim line is automatically
        /// created for the patient within the same database transaction.
        /// </summary>
        /// <param name="dto">The request containing the appointment ID and the new status.</param>
        /// <returns>Ok with message, if the appointment status was successfully updated.</returns>
        /// <response code="200">The appointment status was successfully updated and any required claim line was created.</response>
        /// <response code="400">The request is invalid or the requested status change is not allowed.</response>
        /// <response code="401">The authenticated user could not be identified.</response>
        /// <response code="404">The specified appointment could not be found.</response>
        /// <response code="409">The appointment has already been claimed.</response>
        [HttpPut("status")]
        [Authorize(Roles = nameof(UserRole.Specialist))]
        public async Task<ActionResult> CreateClaimLine([FromBody] AppointmentUpdateStatusRequestDTO dto)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                await service.UpdateAppointmentStatus(dto);
                return Ok("De afspraak is succesvol opgeslagen en er is een claim voor gemaakt.");
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (AppointmentAlreadyClaimedException ex)
            {
                return Conflict(ex.Message);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
