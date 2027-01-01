namespace Server.Services.Interfaces.Claims;

public interface IInvoiceService
{
    /// <summary>Lists patient invoices matching the requested filters and page.</summary>
    Task<PagedResult<InvoiceOverviewDTO>> GetOverviewAsync(InvoiceSearchRequestDTO query, CancellationToken cancellationToken);

    /// <summary>Reads the payment plan of an uninsured patient's invoice, if one exists.</summary>
    Task<PaymentPlanDTO?> GetPaymentPlanAsync(int id, CancellationToken cancellationToken);

    /// <summary>Saves a payment plan and emails its schedule if it is new and the invoice was already sent.</summary>
    Task SavePaymentPlanAsync(int id, SavePaymentPlanRequestDTO request, CancellationToken cancellationToken);

    /// <summary>Sends a draft PDF to the recipient confirmed by the administration.</summary>
    Task SendAsync(int id, string confirmedEmail, CancellationToken cancellationToken);
}
