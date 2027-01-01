namespace Server.Repositories.Interfaces.Claims;

/// <summary>Persists patient invoices, payment plans and the record of invoice delivery.</summary>
public interface IInvoiceRepository
{
    /// <summary>Filters invoices by list, patient name and status before returning a page.</summary>
    Task<PagedResult<InvoiceOverviewDTO>> GetOverviewAsync(InvoiceSearchRequestDTO query, CancellationToken cancellationToken);

    /// <summary>Loads a tracked invoice with the patient and invoice lines for sending.</summary>
    Task<Invoice?> GetForSendingAsync(int id, CancellationToken cancellationToken);

    /// <summary>Reads the invoice and its current payment plan.</summary>
    Task<Invoice?> GetWithPaymentPlanAsync(int id, CancellationToken cancellationToken);

    /// <summary>Locks the invoice and saves the payment plan and any delivery record together.</summary>
    Task UpdatePaymentPlanAsync(int id, Func<Invoice, Task<EmailMessage?>> update, CancellationToken cancellationToken);

    /// <summary>Persists changes to the tracked invoice.</summary>
    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>Saves the email record and the updated invoice together after successful sending.</summary>
    Task RecordSentEmailAsync(EmailMessage message, CancellationToken cancellationToken);
}
