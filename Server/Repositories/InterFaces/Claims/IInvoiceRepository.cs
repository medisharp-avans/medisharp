namespace Server.Repositories.Interfaces.Claims;

public interface IInvoiceRepository
{
    Task<PagedResult<InvoiceOverviewDTO>> GetOverviewAsync(PagedQuery query, bool sent, CancellationToken cancellationToken);
    Task<Invoice?> GetForSendingAsync(int id, CancellationToken cancellationToken);
    Task<Invoice?> GetWithPaymentPlanAsync(int id, CancellationToken cancellationToken);
    Task UpdatePaymentPlanAsync(int id, Action<Invoice> update, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
    Task RecordSentEmailAsync(EmailMessage message, CancellationToken cancellationToken);
}
