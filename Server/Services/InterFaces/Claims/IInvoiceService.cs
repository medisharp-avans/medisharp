namespace Server.Services.Interfaces.Claims;

public interface IInvoiceService
{
    /// <summary>Lists patient invoices matching the requested filters and page.</summary>
    Task<PagedResult<InvoiceOverviewDTO>> GetOverviewAsync(InvoiceSearchRequestDTO query, CancellationToken cancellationToken);

    /// <summary>Reads the payment plan of an uninsured patient's invoice, if one exists.</summary>
    Task<PaymentPlanDTO?> GetPaymentPlanAsync(int id, CancellationToken cancellationToken);

    /// <summary>Saves a valid payment plan for a draft or unpaid invoice without an insurer.</summary>
    Task SavePaymentPlanAsync(int id, SavePaymentPlanRequestDTO request, CancellationToken cancellationToken);

    /// <summary>Sends a draft PDF to the recipient confirmed by the administration.</summary>
    Task SendAsync(int id, string confirmedEmail, CancellationToken cancellationToken);
}
