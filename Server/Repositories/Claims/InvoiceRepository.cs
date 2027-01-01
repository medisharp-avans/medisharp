using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Repositories.Interfaces.Claims;

namespace Server.Repositories.Claims;

/// <summary>Reads invoices for review and persists changes to their dispatch status.</summary>
public sealed class InvoiceRepository(AppDbContext context) : IInvoiceRepository
{
    /// <inheritdoc />
    public async Task<PagedResult<InvoiceOverviewDTO>> GetOverviewAsync(
        InvoiceSearchRequestDTO query, CancellationToken cancellationToken)
    {
        var invoices = context.Invoices.AsNoTracking().Where(invoice => invoice.InvoiceLines.Any());
        invoices = query.Sent
            ? invoices.Where(invoice => invoice.Status != InvoiceStatus.Draft && invoice.Status != InvoiceStatus.Sending)
            : invoices.Where(invoice => invoice.Status == InvoiceStatus.Draft || invoice.Status == InvoiceStatus.Sending);

        if (query.Status is { } status)
            invoices = invoices.Where(invoice => invoice.Status == status);

        var matches = invoices
            .Select(invoice => new
            {
                invoice.Id,
                invoice.InvoiceDateTime,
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
            .Select(invoice => new
            {
                invoice.Id,
                invoice.InvoiceDateTime,
                invoice.Reason,
                invoice.Status,
                invoice.InvoiceNumber,
                invoice.Amount,
                invoice.HasPaymentPlan,
                invoice.Recipient.Email,
                PatientName = invoice.Recipient.FirstName != null && invoice.Recipient.LastName != null
                    ? invoice.Recipient.FirstName + " " + (invoice.Recipient.NamePrefix == null ? "" : invoice.Recipient.NamePrefix + " ") + invoice.Recipient.LastName
                    : invoice.Recipient.AccountFirstName == null
                        ? null
                        : invoice.Recipient.AccountFirstName + " " + (invoice.Recipient.AccountPrefix == null ? "" : invoice.Recipient.AccountPrefix + " ") + invoice.Recipient.AccountLastName
            });

        if (query.Search?.Trim() is { Length: > 0 } search)
            matches = matches.Where(invoice => invoice.PatientName != null && invoice.PatientName.Contains(search));

        var count = await matches.CountAsync(cancellationToken);
        var page = Math.Min(query.Page, Math.Max(1, (int)Math.Ceiling(count / (double)query.PageSize)));
        var ordered = query.Sent
            ? matches.OrderByDescending(invoice => invoice.InvoiceDateTime).ThenByDescending(invoice => invoice.Id)
            : matches.OrderBy(invoice => invoice.InvoiceDateTime).ThenBy(invoice => invoice.Id);
        var rows = await ordered.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(cancellationToken);

        return new PagedResult<InvoiceOverviewDTO>
        {
            Page = page,
            PageSize = query.PageSize,
            TotalCount = count,
            Items = rows.Select(row => new InvoiceOverviewDTO(row.Id, row.PatientName ?? "Naam onbekend",
                row.Email, row.Reason, row.Status, row.Amount, row.InvoiceNumber, row.HasPaymentPlan)).ToList()
        };
    }

    /// <inheritdoc />
    public Task<Invoice?> GetForSendingAsync(int id, CancellationToken cancellationToken) =>
        context.Invoices
            .Include(invoice => invoice.InvoiceLines)
                .ThenInclude(line => line.Appointment.Patient.User)
            .SingleOrDefaultAsync(invoice => invoice.Id == id, cancellationToken);

    /// <inheritdoc />
    public Task<Invoice?> GetWithPaymentPlanAsync(int id, CancellationToken cancellationToken) =>
        context.Invoices.AsNoTracking().Include(invoice => invoice.PaymentPlan)
            .SingleOrDefaultAsync(invoice => invoice.Id == id, cancellationToken);

    /// <inheritdoc />
    public async Task UpdatePaymentPlanAsync(int id, Func<Invoice, Task<EmailMessage?>> update, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Lock the invoice before reading the plan, so simultaneous saves cannot both add a first plan.
        var invoice = await context.Invoices
            .FromSqlInterpolated($"SELECT * FROM dbo.invoices WITH (UPDLOCK) WHERE id = {id}")
            .Include(invoice => invoice.PaymentPlan)
            .Include(invoice => invoice.InvoiceLines)
                .ThenInclude(line => line.Appointment.Patient.User)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Deze nota bestaat niet.");

        var delivery = await update(invoice);
        if (delivery is not null)
            context.EmailMessages.Add(delivery);

        // Finish the save even if the request disconnects after the mail has been sent.
        await SaveAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
    }

    /// <inheritdoc />
    public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    /// <inheritdoc />
    public Task RecordSentEmailAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        context.EmailMessages.Add(message);
        return SaveAsync(cancellationToken);
    }
}
