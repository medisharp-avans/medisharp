using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Controllers
{
    /// <summary>
    /// Manages external iCal/ICS calendar integration endpoints for specialists.
    /// </summary>
    /// <param name="service">The agenda service responsible for calendar synchronization and connection management.</param>
    [ApiController]
    [RequiresFeature(Feature.CalendarSync)]
    [Route("api/calendar")]
    [Authorize]
    public class CalendarController(IAgendaService service) : ControllerBase
    {

        /// <summary>
        /// Connects an external iCal/ICS calendar feed to a specialist and performs an initial synchronization.
        /// </summary>
        /// <param name="request">The request payload containing the specialist ID and the iCal/ICS URL.</param>
        /// <returns>A confirmation message when the calendar has been connected and synchronized.</returns>
        /// <response code="200">Returns a confirmation message indicating the calendar is connected and synced.</response>
        /// <response code="400">If the request model is invalid or the iCal/ICS URL is unreachable or invalid.</response>
        [HttpPost("connect")]
        [Authorize(Roles = nameof(UserRole.Specialist))]
        public async Task<IActionResult> Connect([FromBody] ConnectIcalRequestDTO request)
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid) return BadRequest();

            try
            {
                await service.SaveAndSyncUrlAsync(userId, request.IcalUrl);
                return Ok(new { message = "Agenda gekoppeld en gesynchroniseerd." });
            }
            catch (ArgumentException)
            {
                return BadRequest(new { message = "De iCal/ICS-link kon niet worden gevonden." });
            }
        }

        /// <summary>
        /// Retrieves the external calendar connection status for a specific specialist.
        /// </summary>
        /// <returns>An object indicating whether an external calendar is currently connected.</returns>
        /// <response code="200">Returns the connection status (<c>connected: true/false</c>).</response>
        [HttpGet("status")]
        [Authorize(Roles = nameof(UserRole.Specialist))]
        public async Task<IActionResult> Status()
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            return Ok(new { connected = await service.IsConnectedAsync(userId) });
        }

        /// <summary>
        /// Disconnects a specialist's external calendar and removes all associated synced events.
        /// </summary>
        /// <returns>No content upon successful disconnection.</returns>
        /// <response code="204">The calendar connection and synced events have been removed.</response>
        [HttpDelete("disconnect")]
        [Authorize(Roles = nameof(UserRole.Specialist))]
        public async Task<IActionResult> Disconnect()
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            await service.DisconnectAsync(userId);

            return NoContent();
        }
    }
}
