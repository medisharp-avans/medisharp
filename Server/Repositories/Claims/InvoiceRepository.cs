using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Repositories.Interfaces.Claims;

namespace Server.Repositories.Claims;

/// <summary>Reads invoices for review and persists changes to their dispatch status.</summary>
public sealed class InvoiceRepository(AppDbContext context) : IInvoiceRepository
{
    public async Task<PagedResult<InvoiceDraftDTO>> GetDraftsAsync(PagedQuery query, CancellationToken cancellationToken)
    {
        var drafts = context.Invoices.AsNoTracking().Where(invoice =>
            (invoice.Status == InvoiceStatus.Draft || invoice.Status == InvoiceStatus.Sending) &&
            invoice.InvoiceLines.Any());

        var count = await drafts.CountAsync(cancellationToken);
        var page = Math.Min(query.Page, Math.Max(1, (int)Math.Ceiling(count / (double)query.PageSize)));
        var rows = await drafts
            .OrderBy(invoice => invoice.InvoiceDateTime)
            .ThenBy(invoice => invoice.Id)
            .Skip((page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(invoice => new
            {
                invoice.Id,
                invoice.Reason,
                invoice.Status,
                Amount = invoice.InvoiceLines.Sum(line => line.Amount),
                Recipient = invoice.InvoiceLines.OrderBy(line => line.Id).Select(line => new
                {
                    line.Appointment.Patient.FirstName,
                    line.Appointment.Patient.NamePrefix,
                    line.Appointment.Patient.LastName,
                    AccountFirstName = line.Appointment.Patient.User!.FirstName,
                    AccountPrefix = line.Appointment.Patient.User!.NamePrefix,
                    AccountLastName = line.Appointment.Patient.User!.LastName,
                    Email = line.Appointment.Patient.User!.Email ?? line.Appointment.Patient.Email
                }).First()
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<InvoiceDraftDTO>
        {
            Page = page,
            PageSize = query.PageSize,
            TotalCount = count,
            Items = rows.Select(row => new InvoiceDraftDTO(row.Id,
                Patient.FormatDisplayName(row.Recipient.FirstName, row.Recipient.NamePrefix, row.Recipient.LastName,
                    row.Recipient.AccountFirstName, row.Recipient.AccountPrefix, row.Recipient.AccountLastName)
                    ?? "Naam onbekend",
                row.Recipient.Email, row.Reason, row.Status, row.Amount)).ToList()
        };
    }

    public Task<Invoice?> GetForSendingAsync(int id, CancellationToken cancellationToken) =>
        context.Invoices
            .Include(invoice => invoice.InvoiceLines)
                .ThenInclude(line => line.Appointment.Patient.User)
            .SingleOrDefaultAsync(invoice => invoice.Id == id, cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public Task RecordSentEmailAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        context.EmailMessages.Add(message);
        return SaveAsync(cancellationToken);
    }
}
