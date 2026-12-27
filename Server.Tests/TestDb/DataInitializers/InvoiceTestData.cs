using Microsoft.EntityFrameworkCore;

namespace Server.Tests.TestDb.DataInitializers;

internal static class InvoiceTestData
{
    public static async Task<int> CreateAsync(AppDbContext db, InvoiceStatus status = InvoiceStatus.Draft,
        InvoiceReason reason = InvoiceReason.NoInsurer, string? recipientEmail = null)
    {
        var patient = await db.Patients.Include(p => p.User).SingleAsync(p => p.Bsn == "111222333");
        if (recipientEmail is not null)
            patient.User!.Email = recipientEmail;
        if (reason == InvoiceReason.NoInsurer)
            patient.EncryptedPolicyNumber = null;

        var specialistId = await db.Specialists.Where(s => s.Specialism == Specialism.Cardiologie)
            .Select(s => s.Id).SingleAsync();
        var start = DateTime.UtcNow.Date.AddDays(-1).AddHours(10);
        while (await db.Appointments.AnyAsync(a => a.SpecialistId == specialistId && a.StartTime == start))
            start = start.AddDays(-1);

        var invoice = new Invoice
        {
            Status = status,
            Reason = reason,
            InvoiceDateTime = start,
            InvoiceNumber = status == InvoiceStatus.Draft ? null : $"TEST-{start:yyyyMMddHHmm}",
            DueDate = status == InvoiceStatus.Draft ? null : DateOnly.FromDateTime(start.AddDays(30)),
            InvoiceLines = [new InvoiceLine
            {
                Amount = 150m,
                Appointment = new Appointment
                {
                    PatientId = patient.Id,
                    SpecialistId = specialistId,
                    Status = AppointmentStatus.Voltooid,
                    StartTime = start,
                    EndTime = start.AddMinutes(30),
                    TreatmentCode = "ABC123"
                }
            }]
        };
        db.Invoices.Add(invoice);
        if (!await db.AdministrationEmployee.AnyAsync())
            db.Add(new AdministrationEmployee
            {
                User = TestDbInitializer.CreateUser("Sanne", "Testpersoon", "dec04-staff@example.test",
                    UserRole.Administratiemedewerker)
            });
        await db.SaveChangesAsync();
        return invoice.Id;
    }
}
