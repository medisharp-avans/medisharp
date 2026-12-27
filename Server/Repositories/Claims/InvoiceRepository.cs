using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Repositories.Interfaces.Claims;

namespace Server.Repositories.Claims;

/// <summary>Reads invoices for review and persists changes to their dispatch status.</summary>
public sealed class InvoiceRepository(AppDbContext context) : IInvoiceRepository
{
    public async Task<PagedResult<InvoiceOverviewDTO>> GetOverviewAsync(
        PagedQuery query, bool sent, CancellationToken cancellationToken)
    {
        var invoices = context.Invoices.AsNoTracking().Where(invoice => invoice.InvoiceLines.Any());
        invoices = sent
            ? invoices.Where(invoice => invoice.Status != InvoiceStatus.Draft && invoice.Status != InvoiceStatus.Sending)
            : invoices.Where(invoice => invoice.Status == InvoiceStatus.Draft || invoice.Status == InvoiceStatus.Sending);

        var count = await invoices.CountAsync(cancellationToken);
        var page = Math.Min(query.Page, Math.Max(1, (int)Math.Ceiling(count / (double)query.PageSize)));
        var ordered = sent
            ? invoices.OrderByDescending(invoice => invoice.InvoiceDateTime).ThenByDescending(invoice => invoice.Id)
            : invoices.OrderBy(invoice => invoice.InvoiceDateTime).ThenBy(invoice => invoice.Id);
        var rows = await ordered
            .Skip((page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(invoice => new
            {
                invoice.Id,
                invoice.Reason,
                invoice.Status,
                invoice.InvoiceNumber,
                HasPaymentPlan = invoice.PaymentPlan != null,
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

        return new PagedResult<InvoiceOverviewDTO>
        {
            Page = page,
            PageSize = query.PageSize,
            TotalCount = count,
            Items = rows.Select(row => new InvoiceOverviewDTO(row.Id,
                Patient.FormatDisplayName(row.Recipient.FirstName, row.Recipient.NamePrefix, row.Recipient.LastName,
                    row.Recipient.AccountFirstName, row.Recipient.AccountPrefix, row.Recipient.AccountLastName)
                    ?? "Naam onbekend",
                row.Recipient.Email, row.Reason, row.Status, row.Amount, row.InvoiceNumber, row.HasPaymentPlan)).ToList()
        };
    }

    public Task<Invoice?> GetForSendingAsync(int id, CancellationToken cancellationToken) =>
        context.Invoices
            .Include(invoice => invoice.InvoiceLines)
                .ThenInclude(line => line.Appointment.Patient.User)
            .SingleOrDefaultAsync(invoice => invoice.Id == id, cancellationToken);

    public Task<Invoice?> GetWithPaymentPlanAsync(int id, CancellationToken cancellationToken) =>
        context.Invoices.AsNoTracking().Include(invoice => invoice.PaymentPlan)
            .SingleOrDefaultAsync(invoice => invoice.Id == id, cancellationToken);

    public async Task UpdatePaymentPlanAsync(int id, Action<Invoice> update, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Lock the invoice before reading the plan, so simultaneous saves cannot both add a first plan.
        var invoice = await context.Invoices
            .FromSqlInterpolated($"SELECT * FROM dbo.invoices WITH (UPDLOCK) WHERE id = {id}")
            .Include(invoice => invoice.PaymentPlan)
            .Include(invoice => invoice.InvoiceLines)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Deze nota bestaat niet.");

        update(invoice);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public Task RecordSentEmailAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        context.EmailMessages.Add(message);
        return SaveAsync(cancellationToken);
    }
}
