namespace Server.Data.DevelopmentSeed;

// Invoices, payment plans and reminders (DEC-04).
internal sealed partial class DevelopmentSeedBuilder
{
    // ===== Invoices =====

    private void AddInvoices()
    {
        // 1. No insurer: the completed appointments of patients without a policy number, sometimes two on one invoice.
        var uninsured = _patients.Where(p => !p.HasInsurance && _unclaimed.ContainsKey(p)).ToList();
        var invoiceNumber = 0;
        foreach (var patient in uninsured)
        {
            var appointments = _unclaimed[patient];
            while (appointments.Count > 0 && invoiceNumber < 16)
            {
                var take = invoiceNumber % 3 == 2 ? 2 : 1;
                var lines = appointments.Take(take).ToList();
                appointments.RemoveRange(0, lines.Count);
                NewInvoice(InvoiceReason.NoInsurer, lines.Max(a => a.EndTime).AddDays(1), [.. lines.Select(a => (a, Cost(a)))], invoiceNumber++);
            }
        }

        // 2. Late cancellations: 6 invoiced, 2 not yet (so the administration has something to do).
        var lateCancellations = _appointments.Where(a => a.Status == AppointmentStatus.TeLaatGeannuleerd).OrderBy(a => a.StartTime).ToList();
        foreach (var appointment in lateCancellations.Take(lateCancellations.Count - 2))
            NewInvoice(InvoiceReason.LateCancellation, appointment.StartTime.AddDays(1), [(appointment, Cost(appointment))], invoiceNumber++);

        // 3. The insurer did not (fully) reimburse the care: the patient pays the difference.
        var unpaidLines = _claims
            .Where(c => c.Status == ClaimStatus.Processed)
            .SelectMany(c => c.ClaimLines.Select(l => (Claim: c, Line: l)))
            .Where(x => x.Line.ReimbursedAmount < x.Line.SubmittedAmount)
            .Take(14);
        foreach (var (claim, line) in unpaidLines)
            NewInvoice(InvoiceReason.NotReimbursed, claim.LastModifiedAt.AddDays(1),
                [(line.Appointment, line.SubmittedAmount - line.ReimbursedAmount!.Value)], invoiceNumber++);
    }

    // What happens to an invoice that is overdue, repeated over the overdue invoices.
    private enum Overdue { OneReminder, TwoReminders, PaymentPlan, Paid, Collection, WrittenOff }

    private static readonly Overdue[] OverdueCycle =
        [Overdue.OneReminder, Overdue.TwoReminders, Overdue.PaymentPlan, Overdue.Paid, Overdue.Collection, Overdue.WrittenOff];

    private int _overdueCount;

    private void NewInvoice(InvoiceReason reason, DateTime invoiceDate, (Appointment Appointment, decimal Amount)[] lines, int number)
    {
        invoiceDate = Min(_now.AddHours(-2), invoiceDate);
        var dueDate = DateOnly.FromDateTime(invoiceDate.AddDays(30));
        var today = DateOnly.FromDateTime(Today);

        var invoice = new Invoice
        {
            InvoiceNumber = $"{DevelopmentDataSeeder.InvoiceNumberPrefix}{invoiceDate.Year}-{++_invoiceCount:D4}",
            Reason = reason,
            InvoiceDateTime = invoiceDate,
            DueDate = dueDate,
            InvoiceLines = [.. lines.Select(l => new InvoiceLine { Appointment = l.Appointment, Amount = l.Amount })]
        };

        var reminders = 0;
        if (dueDate >= today)
        {
            // Not due yet: open, or already paid.
            if (number % 3 == 0)
            {
                invoice.Status = InvoiceStatus.Paid;
                invoice.PaidAt = DateOnly.FromDateTime(Min(Today, invoiceDate.AddDays(5)));
            }
        }
        else
        {
            switch (OverdueCycle[_overdueCount++ % OverdueCycle.Length])
            {
                case Overdue.OneReminder:
                    reminders = 1;
                    break;
                case Overdue.TwoReminders:
                    reminders = 2;
                    break;
                case Overdue.PaymentPlan:
                    reminders = 1;
                    var installments = 3 + 3 * (number % 2);
                    invoice.PaymentPlan = new PaymentPlan
                    {
                        NumberOfInstallments = installments,
                        InstallmentAmount = Math.Round(lines.Sum(l => l.Amount) / installments, 2),
                        StartDate = today.AddDays(-5),
                        Terms = $"Betaalregeling in {installments} maandelijkse termijnen (ontwikkeldata)."
                    };
                    break;
                case Overdue.Paid:
                    reminders = 1;
                    invoice.Status = InvoiceStatus.Paid;
                    invoice.PaidAt = dueDate.AddDays(10) < today ? dueDate.AddDays(10) : today;
                    break;
                case Overdue.Collection:
                    reminders = 2;
                    invoice.Status = InvoiceStatus.SentToCollection;
                    break;
                default:
                    reminders = 2;
                    invoice.Status = InvoiceStatus.WrittenOff;
                    break;
            }
        }

        for (var sequence = 1; sequence <= reminders; sequence++)
        {
            invoice.PaymentReminders.Add(new PaymentReminder
            {
                SequenceNumber = sequence,
                // The first reminder a week after the due date, the second a week later (by phone).
                SentAt = Min(_now.AddMinutes(-5), dueDate.ToDateTime(new TimeOnly(10, 0)).AddDays(7 * sequence)),
                Channel = sequence == 1 ? ReminderChannel.Email : ReminderChannel.Phone
            });
        }

        db.Invoices.Add(invoice);
    }
}
