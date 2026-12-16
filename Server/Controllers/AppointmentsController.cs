using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Exceptions;
using Server.Extensions;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Services.InterFaces;
using System.Security.Claims;

namespace Server.Controllers
{
    /// <summary>
    /// Provides HTTP endpoints for creating and managing appointments.
    /// </summary>
    /// <param name="service">The appointment service used to handle appointment-related business logic.</param>
    [RequiresFeature(Feature.Appointments)]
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
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Retrieves the appointments the logged-in user may see (AFS-04a): a patient and a specialist their own,
        /// a hospital employee all of them. Each row says whether the user may cancel or reschedule it now.
        /// </summary>
        /// <param name="from">Start of the period (Dutch local time); default 30 days ago.</param>
        /// <param name="to">End of the period (Dutch local time, exclusive); default 90 days from today.</param>
        /// <returns>The appointments in the period, sorted by start time.</returns>
        /// <response code="200">The appointments.</response>
        /// <response code="400">The period is invalid.</response>
        /// <response code="401">The user is not logged in.</response>
        /// <response code="403">The role may not see appointments.</response>
        [HttpGet]
        [Authorize(Roles = AppointmentRoles)]
        public async Task<ActionResult<List<AppointmentOverviewItemDTO>>> GetAppointments(
            [FromQuery] DateTime? from, [FromQuery] DateTime? to)
        {
            if (!TryGetCaller(out var userId, out var role))
                return Unauthorized();

            try
            {
                return Ok(await service.GetAppointmentsAsync(userId, role, from, to));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }

        /// <summary>
        /// Cancels an appointment (AFS-04a). A hospital employee may cancel every appointment, a specialist and a patient only their own.
        /// A patient who cancels less than 24 hours before the start first gets a 409 with <c>requiresConfirmation</c>;
        /// after confirming, the appointment becomes "TeLaatGeannuleerd" and the costs are for the patient (DEC-04).
        /// </summary>
        /// <param name="id">The appointment to cancel.</param>
        /// <param name="dto">Whether the patient confirms that a late cancellation costs them money.</param>
        /// <returns>The new status of the appointment.</returns>
        /// <response code="200">The appointment is cancelled.</response>
        /// <response code="401">The user is not logged in.</response>
        /// <response code="403">The user may not cancel this appointment.</response>
        /// <response code="404">The appointment does not exist.</response>
        /// <response code="409">The appointment already started or was cancelled, or a late cancellation must be confirmed first.</response>
        [HttpPost("{id:int}/cancel")]
        [Authorize(Roles = AppointmentRoles)]
        public async Task<ActionResult<CancelAppointmentResultDTO>> CancelAppointment(int id, CancelAppointmentRequestDTO? dto)
        {
            if (!TryGetCaller(out var userId, out var role))
                return Unauthorized();

            try
            {
                return Ok(await service.CancelAppointmentAsync(id, userId, role, dto?.ConfirmLateCancellation ?? false));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (LateCancellationConfirmationRequiredException ex)
            {
                return Conflict(new { message = ex.Message, requiresConfirmation = true });
            }
            catch (AppointmentNotChangeableException ex)
            {
                return Conflict(ex.Message);
            }
        }

        /// <summary>
        /// Retrieves the free time slots of the same specialist that an appointment can be moved to (AFS-04b).
        /// </summary>
        /// <param name="id">The appointment to move.</param>
        /// <returns>The free slots from tomorrow until three weeks later, sorted by start time.</returns>
        /// <response code="200">The free slots.</response>
        /// <response code="401">The user is not logged in.</response>
        /// <response code="403">The user may not reschedule this appointment.</response>
        /// <response code="404">The appointment does not exist.</response>
        /// <response code="409">The appointment already started or is not planned any more.</response>
        [HttpGet("{id:int}/available-slots")]
        [Authorize(Roles = RescheduleRoles)]
        public async Task<ActionResult<List<AvailableSlotDTO>>> GetAvailableSlots(int id)
        {
            if (!TryGetCaller(out var userId, out var role))
                return Unauthorized();

            return await HandleRescheduleErrorsAsync(async () =>
                Ok(await service.GetAvailableSlotsAsync(id, userId, role)));
        }

        /// <summary>
        /// Moves an appointment to another free time slot of the same specialist (AFS-04b).
        /// A hospital employee may move every appointment, a specialist only their own.
        /// When the slot was taken in the meantime, the original appointment stays unchanged (409).
        /// </summary>
        /// <param name="id">The appointment to move.</param>
        /// <param name="dto">The new start time.</param>
        /// <returns>The new times of the appointment.</returns>
        /// <response code="200">The appointment is moved.</response>
        /// <response code="400">The new time is not a bookable slot.</response>
        /// <response code="401">The user is not logged in.</response>
        /// <response code="403">The user may not reschedule this appointment.</response>
        /// <response code="404">The appointment does not exist.</response>
        /// <response code="409">The new slot is taken, or the appointment can no longer be moved.</response>
        [HttpPost("{id:int}/reschedule")]
        [Authorize(Roles = RescheduleRoles)]
        public async Task<ActionResult<RescheduleAppointmentResultDTO>> RescheduleAppointment(int id, RescheduleAppointmentRequestDTO dto)
        {
            if (!TryGetCaller(out var userId, out var role))
                return Unauthorized();

            if (!ModelState.IsValid || dto.StartTime is null)
                return BadRequest("Kies een nieuw tijdslot.");

            return await HandleRescheduleErrorsAsync(async () =>
                Ok(await service.RescheduleAppointmentAsync(id, userId, role, dto.StartTime.Value)));
        }

        /// <summary>Turns the exceptions of the reschedule service into the matching HTTP status codes.</summary>
        private async Task<ActionResult> HandleRescheduleErrorsAsync(Func<Task<ActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (SlotUnavailableException ex)
            {
                return Conflict(ex.Message);
            }
            catch (AppointmentNotChangeableException ex)
            {
                return Conflict(ex.Message);
            }
        }

        private const string RescheduleRoles = nameof(UserRole.Specialist) + "," + nameof(UserRole.Ziekenhuismedewerker);

        private const string AppointmentRoles =
            nameof(UserRole.Patient) + "," + nameof(UserRole.Specialist) + "," + nameof(UserRole.Ziekenhuismedewerker);

        /// <summary>Reads the user id and role of the logged-in user from the token.</summary>
        private bool TryGetCaller(out int userId, out UserRole role)
        {
            role = default;
            return User.TryGetUserId(out userId)
                && Enum.TryParse(User.FindFirstValue(ClaimTypes.Role), out role);
        }

        /// <summary>
        /// Checks whether the logged-in specialist can plan an appointment at this time for this treatment,
        /// without saving anything. The form calls this before the review step.
        /// </summary>
        /// <param name="startTime">The requested start time (Dutch local time).</param>
        /// <param name="treatmentCode">The treatment code, which sets the duration.</param>
        /// <returns>Whether the time is available and, if not, why.</returns>
        /// <response code="200">The check was done; see <c>available</c> and <c>message</c>.</response>
        /// <response code="401">The authenticated user could not be identified.</response>
        /// <response code="404">The specialist or treatment code could not be found.</response>
        [HttpGet("manual/check")]
        [Authorize(Roles = nameof(UserRole.Specialist))]
        public async Task<ActionResult<AppointmentTimeCheckDTO>> CheckManualAppointmentTime(
            [FromQuery] DateTime startTime,
            [FromQuery] string treatmentCode)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            try
            {
                var reason = await service.CheckManualAppointmentTimeAsync(userId, startTime, treatmentCode);
                return Ok(new AppointmentTimeCheckDTO(reason == null, reason));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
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
                var a = await service.CreateManualAppointmentAsSpecialistAsync(userId, dto);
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
