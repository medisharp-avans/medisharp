using System.Net.Mail;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Repositories.Interfaces.Claims;
using Server.Services.Interfaces;
using Server.Services.Interfaces.Claims;
using Server.Utils;

namespace Server.Services.Claims;

/// <summary>Lets the administration manage patient invoices and confirm delivery of drafts.</summary>
public sealed class InvoiceService(IInvoiceRepository repository, IEmailService email, TimeProvider clock) : IInvoiceService
{
    private const int PaymentTermDays = 30;
    private const string Subject = "Uw nota van De Zachte Heelmeesters";
    private const string Body = "Geachte heer/mevrouw,\n\nIn de bijlage vindt u uw nota.\n\nMet vriendelijke groet,\nDe Zachte Heelmeesters";
    private const string PaymentPlanSubject = "Uw betalingsregeling van De Zachte Heelmeesters";
    private const string PaymentPlanBody = "Geachte heer/mevrouw,\n\nIn de bijlage vindt u uw bestaande nota met het termijnschema van de afgesproken betalingsregeling.\n\nMet vriendelijke groet,\nDe Zachte Heelmeesters";

    /// <inheritdoc />
    public Task<PagedResult<InvoiceOverviewDTO>> GetOverviewAsync(
        InvoiceSearchRequestDTO query, CancellationToken cancellationToken) =>
        repository.GetOverviewAsync(query, cancellationToken);

    /// <inheritdoc />
    public async Task<PaymentPlanDTO?> GetPaymentPlanAsync(int id, CancellationToken cancellationToken)
    {
        var invoice = await repository.GetWithPaymentPlanAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException("Deze nota bestaat niet.");
        EnsureUninsuredInvoice(invoice);

        return invoice.PaymentPlan is { } plan
            ? new PaymentPlanDTO(plan.NumberOfInstallments, plan.InstallmentAmount, plan.StartDate, plan.Terms)
            : null;
    }

    /// <inheritdoc />
    public async Task SavePaymentPlanAsync(int id, SavePaymentPlanRequestDTO request, CancellationToken cancellationToken)
    {
        var startDate = request.StartDate ?? throw new ArgumentException("Vul de startdatum in.");
        if (startDate > DateOnly.MaxValue.AddMonths(-request.NumberOfInstallments))
            throw new ArgumentException("Kies een eerdere startdatum zodat alle termijnen een geldige betaaldatum hebben.");
        if (decimal.Round(request.InstallmentAmount, 2) != request.InstallmentAmount)
            throw new ArgumentException("Vul een termijnbedrag in met maximaal twee decimalen.");

        var deliveryUnconfirmed = false;
        await repository.UpdatePaymentPlanAsync(id, async invoice =>
        {
            EnsureUninsuredInvoice(invoice);
            if (invoice.Status is not (InvoiceStatus.Draft or InvoiceStatus.Open))
                throw new InvalidOperationException("De betalingsregeling kan alleen bij een conceptnota of onbetaalde, verstuurde nota worden gewijzigd.");

            var total = invoice.InvoiceLines.Sum(line => line.Amount);
            if (request.NumberOfInstallments * request.InstallmentAmount != total)
                throw new ArgumentException("De termijnen moeten samen precies gelijk zijn aan het notabedrag.");

            var notifyPatient = invoice.Status == InvoiceStatus.Open && invoice.PaymentPlan is null;
            var plan = invoice.PaymentPlan ??= new PaymentPlan { InvoiceId = invoice.Id };
            plan.NumberOfInstallments = request.NumberOfInstallments;
            plan.InstallmentAmount = request.InstallmentAmount;
            plan.StartDate = startDate;
            plan.Terms = string.IsNullOrWhiteSpace(request.Terms) ? null : request.Terms.Trim();

            if (!notifyPatient)
                return null;

            var (recipient, patientName) = GetInvoiceRecipient(invoice);
            if (string.IsNullOrWhiteSpace(invoice.InvoiceNumber) || invoice.DueDate is not { } dueDate)
                throw new InvalidOperationException("Het notanummer of de vervaldatum van de verstuurde nota ontbreekt.");

            var invoiceDate = DateOnly.FromDateTime(ConvertDateTimeTo.DutchTime(invoice.InvoiceDateTime));
            var pdf = InvoicePdf.Create(invoice.InvoiceNumber, invoiceDate, dueDate, patientName, total, plan);
            try
            {
                await email.SendPdfAsync(recipient, PaymentPlanSubject, PaymentPlanBody, $"{invoice.InvoiceNumber}.pdf", pdf);
            }
            catch (Exception ex) when (IsDeliveryUncertain(ex))
            {
                // SMTP may already have accepted the email. Preserve the plan so retrying the save cannot resend it.
                deliveryUnconfirmed = true;
                return null;
            }
            catch (Exception ex) when (IsDeliveryFailure(ex))
            {
                throw new EmailDeliveryException();
            }

            return CreateEmailRecord(invoice.Id, recipient, PaymentPlanSubject);
        }, cancellationToken);

        if (deliveryUnconfirmed)
            throw new InvalidOperationException("De betalingsregeling is opgeslagen. Controleer of de e-mail is aangekomen, want de verzending kon niet worden bevestigd.");
    }

    private static void EnsureUninsuredInvoice(Invoice invoice)
    {
        if (invoice.Reason != InvoiceReason.NoInsurer)
            throw new InvalidOperationException("Een betalingsregeling is beschikbaar bij een nota voor een onverzekerde patiënt.");
    }

    /// <inheritdoc />
    public async Task SendAsync(int id, string confirmedEmail, CancellationToken cancellationToken)
    {
        var invoice = await repository.GetForSendingAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException("Deze nota bestaat niet.");

        if (invoice.Status == InvoiceStatus.Sending)
            throw new InvalidOperationException("De verzending is bezig of nog niet bevestigd.");
        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Deze nota staat niet klaar om te versturen.");

        var (recipient, patientName) = GetInvoiceRecipient(invoice);
        if (!string.Equals(recipient, confirmedEmail, StringComparison.Ordinal))
            throw new InvalidOperationException("Het e-mailadres is gewijzigd. Open de nota opnieuw en controleer de ontvanger.");

        var sendTime = clock.GetUtcNow().UtcDateTime;
        var sendDate = DateOnly.FromDateTime(ConvertDateTimeTo.DutchTime(sendTime));
        var dueDate = sendDate.AddDays(PaymentTermDays);
        var number = FormattableString.Invariant($"NOTA-{sendDate.Year:D4}-{invoice.Id:D6}");

        // Claim the send before contacting SMTP so concurrent confirmations cannot both send the invoice.
        invoice.Status = InvoiceStatus.Sending;
        try
        {
            await repository.SaveAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("De nota is ondertussen gewijzigd. Ververs het overzicht.");
        }

        byte[] pdf;
        try
        {
            // Read the latest plan after reserving the send, when it can no longer be edited.
            var plan = invoice.Reason == InvoiceReason.NoInsurer
                ? (await repository.GetWithPaymentPlanAsync(id, cancellationToken))?.PaymentPlan
                : null;
            pdf = InvoicePdf.Create(number, sendDate, dueDate, patientName, invoice.InvoiceLines.Sum(line => line.Amount), plan);
        }
        catch
        {
            invoice.Status = InvoiceStatus.Draft;
            await repository.SaveAsync(CancellationToken.None);
            throw;
        }

        try
        {
            await email.SendPdfAsync(recipient, Subject, Body, $"{number}.pdf", pdf);
        }
        catch (Exception ex) when (IsDeliveryUncertain(ex))
        {
            // A timeout can occur after SMTP accepted the message. Keep the reservation for verification.
            throw new InvalidOperationException("Verzending kon niet worden bevestigd. Controleer de verzending voordat je het opnieuw probeert.");
        }
        catch (Exception ex) when (IsDeliveryFailure(ex))
        {
            invoice.Status = InvoiceStatus.Draft;
            await repository.SaveAsync(CancellationToken.None);
            throw new EmailDeliveryException();
        }

        invoice.InvoiceNumber = number;
        invoice.InvoiceDateTime = sendTime;
        invoice.DueDate = dueDate;
        invoice.Status = InvoiceStatus.Open;
        await repository.RecordSentEmailAsync(CreateEmailRecord(invoice.Id, recipient, Subject), CancellationToken.None);
    }

    private static (string Recipient, string PatientName) GetInvoiceRecipient(Invoice invoice)
    {
        var patient = invoice.InvoiceLines.FirstOrDefault()?.Appointment.Patient;
        if (patient is null || invoice.InvoiceLines.Any(line => line.Appointment.PatientId != patient.Id))
            throw new InvalidOperationException("Deze nota kan niet aan één patiënt worden gekoppeld.");

        var address = patient.User?.Email ?? patient.Email;
        if (!MailAddress.TryCreate(address, out var recipient) || !string.Equals(address, recipient.Address, StringComparison.Ordinal))
            throw new InvalidOperationException("Vul eerst een geldig e-mailadres in bij de patiënt.");

        var patientName = Patient.FormatDisplayName(patient.FirstName, patient.NamePrefix, patient.LastName,
            patient.User?.FirstName, patient.User?.NamePrefix, patient.User?.LastName);
        if (string.IsNullOrWhiteSpace(patientName))
            throw new InvalidOperationException("De naam van de patiënt ontbreekt. Vul deze eerst in.");

        return (recipient.Address, patientName);
    }

    private static bool IsDeliveryUncertain(Exception ex) =>
        ex is OperationCanceledException ||
        ex is SmtpException { StatusCode: SmtpStatusCode.GeneralFailure } smtp &&
        smtp.InnerException is not SocketException { SocketErrorCode: SocketError.ConnectionRefused or SocketError.HostNotFound };

    private static bool IsDeliveryFailure(Exception ex) =>
        ex is SmtpException or IOException or UnauthorizedAccessException or InvalidOperationException;

    private EmailMessage CreateEmailRecord(int invoiceId, string recipient, string subject) =>
        new()
        {
            InvoiceId = invoiceId,
            RecipientEmail = recipient,
            Subject = subject,
            Type = EmailType.Invoice,
            SentAt = clock.GetUtcNow().UtcDateTime
        };
}
