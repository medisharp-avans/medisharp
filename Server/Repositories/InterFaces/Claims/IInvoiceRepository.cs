namespace Server.Repositories.Interfaces.Claims;

public interface IInvoiceRepository
{
    Task<PagedResult<InvoiceDraftDTO>> GetDraftsAsync(PagedQuery query, CancellationToken cancellationToken);
    Task<Invoice?> GetForSendingAsync(int id, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
    Task RecordSentEmailAsync(EmailMessage message, CancellationToken cancellationToken);
}
