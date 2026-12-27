using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Server.Extensions;
using Server.Services.Claims;

namespace Server.Controllers
{
    /// <summary>Patient invoices for the administration (DEC-04).</summary>
    [Route("api/invoices")]
    [RequiresFeature(Feature.PatientInvoicing)]
    [Authorize(Roles = nameof(UserRole.Administratiemedewerker))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public sealed class InvoiceController(InvoiceService service) : BaseApiController
    {
        /// <summary>Lists the invoices that are ready for review or awaiting a delivery result.</summary>
        [HttpGet("drafts")]
        public async Task<ActionResult<PagedResult<InvoiceDraftDTO>>> GetDrafts(
            [FromQuery] PagedQuery query, CancellationToken cancellationToken) =>
            Ok(await service.GetDraftsAsync(query, cancellationToken));

        /// <summary>Sends the invoice after the administration confirms the recipient.</summary>
        [HttpPost("{id:int}/send")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> Send(int id, SendPatientInvoiceRequestDTO request, CancellationToken cancellationToken)
        {
            await service.SendAsync(id, request.RecipientEmail, cancellationToken);
            return NoContent();
        }
    }
}
