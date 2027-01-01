using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Server.Extensions;
using Server.Services.Interfaces.Claims;

namespace Server.Controllers
{
    /// <summary>Patient invoices for the administration (DEC-04).</summary>
    [Route("api/invoices")]
    [RequiresFeature(Feature.PatientInvoicing)]
    [Authorize(Roles = nameof(UserRole.Administratiemedewerker))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public sealed class InvoiceController(IInvoiceService service) : BaseApiController
    {
        /// <summary>Lists the invoices that are ready for review or awaiting a delivery result.</summary>
        [HttpGet("drafts")]
        public async Task<ActionResult<PagedResult<InvoiceOverviewDTO>>> GetDrafts(
            [FromQuery] PagedQuery query, CancellationToken cancellationToken) =>
            await Search(new InvoiceSearchRequestDTO { Page = query.Page, PageSize = query.PageSize }, cancellationToken);

        /// <summary>Lists patient invoices that have been sent.</summary>
        [HttpGet("sent")]
        public async Task<ActionResult<PagedResult<InvoiceOverviewDTO>>> GetSent(
            [FromQuery] PagedQuery query, CancellationToken cancellationToken) =>
            await Search(new InvoiceSearchRequestDTO { Sent = true, Page = query.Page, PageSize = query.PageSize }, cancellationToken);

        /// <summary>Searches draft or sent invoices. Filters are supplied in the request body.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<InvoiceOverviewDTO>>> Search(
            InvoiceSearchRequestDTO query, CancellationToken cancellationToken) =>
            Ok(await service.GetOverviewAsync(query, cancellationToken));

        /// <summary>Reads the payment plan attached to an uninsured patient's invoice.</summary>
        [HttpGet("{id:int}/payment-plan")]
        [ProducesResponseType<PaymentPlanDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<PaymentPlanDTO>> GetPaymentPlan(int id, CancellationToken cancellationToken)
        {
            var plan = await service.GetPaymentPlanAsync(id, cancellationToken);
            return plan is null ? NoContent() : Ok(plan);
        }

        /// <summary>Stores a payment plan and emails its schedule when first added to a sent invoice.</summary>
        [HttpPut("{id:int}/payment-plan")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> SavePaymentPlan(
            int id, SavePaymentPlanRequestDTO request, CancellationToken cancellationToken)
        {
            await service.SavePaymentPlanAsync(id, request, cancellationToken);
            return NoContent();
        }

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
