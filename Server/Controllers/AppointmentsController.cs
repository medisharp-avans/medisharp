using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Authorization;
using Server.Exceptions;
using Server.Extensions;
using Server.Services.Interfaces;
using System.Security.Claims;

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
        [AuthorizeRoles(UserRole.Specialist)]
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
                    string.IsNullOrWhiteSpace(a.Patient.User?.FullName)
                        ? $"{a.Patient.FirstName} {a.Patient.LastName}".Trim()
                        : a.Patient.User.FullName,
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

        /// <summary>Lists automatically scheduled referrals that exceeded the three-week target.</summary>
        [RequiresFeature(Feature.Appointments)]
        [RequiresFeature(Feature.AppointmentAutoScheduling)]
        [HttpGet("overdue-referrals")]
        [AuthorizeRoles(UserRole.Ziekenhuismedewerker)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType<PagedResult<OverdueReferralAppointmentDTO>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<PagedResult<OverdueReferralAppointmentDTO>>> GetOverdueReferrals(
            [FromQuery] PagedQuery query, CancellationToken cancellationToken) =>
            Ok(await service.GetOverdueReferralAppointmentsAsync(query, cancellationToken));

        /// <summary>
        /// Retrieves the appointments the logged-in user may see (AFS-04a): a patient and a specialist their own,
        /// a hospital employee all of them. Each row says whether the user may cancel or reschedule it now.
        /// </summary>
        /// <param name="from">Start of the period (Dutch local time); default 30 days ago, for a patient no limit (PAT-02b).</param>
        /// <param name="to">End of the period (Dutch local time, exclusive); default 90 days from today, for a patient no limit.</param>
        /// <returns>The appointments in the period, sorted by start time.</returns>
        /// <response code="200">The appointments.</response>
        /// <response code="400">The period is invalid.</response>
        /// <response code="401">The user is not logged in.</response>
        /// <response code="403">The role may not see appointments.</response>
        [RequiresFeature(Feature.Appointments)]
        [HttpGet]
        [AuthorizeRoles(UserRole.Patient, UserRole.Specialist, UserRole.Ziekenhuismedewerker)]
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
        [RequiresFeature(Feature.AppointmentCancel)]
        [HttpPost("{id:int}/cancel")]
        [AuthorizeRoles(UserRole.Patient, UserRole.Specialist, UserRole.Ziekenhuismedewerker)]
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
        [RequiresFeature(Feature.AppointmentReschedule)]
        [HttpGet("{id:int}/available-slots")]
        [AuthorizeRoles(UserRole.Specialist, UserRole.Ziekenhuismedewerker)]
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
        [RequiresFeature(Feature.AppointmentReschedule)]
        [HttpPost("{id:int}/reschedule")]
        [AuthorizeRoles(UserRole.Specialist, UserRole.Ziekenhuismedewerker)]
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
        [RequiresFeature(Feature.AppointmentPlanning)]
        [HttpGet("manual/check")]
        [AuthorizeRoles(UserRole.Specialist)]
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
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Creates a follow-up appointment for the authenticated specialist.
        /// </summary>
        /// <param name="dto">The patient, start time and treatment code.</param>
        /// <returns>The created appointment.</returns>
        /// <response code="200">The appointment was successfully created.</response>
        /// <response code="400">The request is invalid or contains an invalid appointment time.</response>
        /// <response code="401">The authenticated user could not be identified.</response>
        /// <response code="404">The patient or specialist could not be found.</response>
        /// <response code="409">The requested time slot is unavailable.</response>
        [RequiresFeature(Feature.AppointmentPlanning)]
        [HttpPost("manual")]
        [AuthorizeRoles(UserRole.Specialist)]
        public async Task<ActionResult<AppointmentResponseDTO>> PostManualAppointment(CreateManualAppointmentRequestDTO dto)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest(ModelState);

            // KeyNotFoundException (404), SlotUnavailableException (409) and ArgumentException (400) are handled by ApiExceptionHandler.
            var a = await service.CreateManualAppointmentAsSpecialistAsync(userId, dto);
            return Ok(new AppointmentResponseDTO(
                a.Id, a.PatientId, null, a.SpecialistId, a.ReferralId,
                ConvertDateTimeTo.DutchTime(a.StartTime), ConvertDateTimeTo.DutchTime(a.EndTime), a.Status));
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
        /// <response code="403">The authenticated user could not be identified with the specified appointment to be updated</response>
        /// <response code="404">The specified appointment could not be found.</response>
        /// <response code="409">The appointment has already been claimed.</response>
        [HttpPut("status")]
        [AuthorizeRoles(UserRole.Specialist)]
        public async Task<ActionResult> CreateClaimLine([FromBody] AppointmentUpdateStatusRequestDTO dto)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                await service.UpdateAppointmentStatus(userId, dto);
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
            catch (UnauthorizedAccessException ex)
            {
                return Forbid(ex.Message);
            }
        }
    }
}
