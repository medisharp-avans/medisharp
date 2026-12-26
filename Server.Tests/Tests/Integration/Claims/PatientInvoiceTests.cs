using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration.Claims;

[TestClass]
[TestCategory("DEC-04")]
public class PatientInvoiceTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    [TestMethod]
    public async Task CompleteAppointment_WithoutInsurance_PreparesPatientInvoiceWithoutInsurerClaim()
    {
        var cancellationToken = TestContext.CancellationToken;
        var patient = await DbContext.Patients.SingleAsync(p => p.Bsn == "111222333", cancellationToken);
        patient.EncryptedPolicyNumber = null;
        var specialist = await DbContext.Specialists.SingleAsync(
            s => s.Specialism == Specialism.Cardiologie, cancellationToken);
        var treatment = await DbContext.TreatmentCodes.SingleAsync(t => t.Code == "ABC123", cancellationToken);
        var start = DateTime.UtcNow.Date.AddDays(-1).AddHours(10);
        var appointment = new Appointment
        {
            Patient = patient,
            Specialist = specialist,
            TreatmentCode = treatment.Code,
            StartTime = start,
            EndTime = start.AddMinutes(treatment.DurationInQuarters * 15),
            Status = AppointmentStatus.Ingepland
        };
        DbContext.Appointments.Add(appointment);
        await DbContext.SaveChangesAsync(cancellationToken);

        await using var api = await ReferralTestApi.StartAsync();
        using var client = api.CreateClient(UserRole.Specialist, specialist.UserId);
        using var response = await client.PutAsJsonAsync("/api/appointments/status",
            new AppointmentUpdateStatusRequestDTO
            {
                AppointmentId = appointment.Id,
                Status = AppointmentStatus.Voltooid
            }, cancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode,
            await response.Content.ReadAsStringAsync(cancellationToken));

        var storedAppointment = await DbContext.Appointments.AsNoTracking()
            .SingleAsync(a => a.Id == appointment.Id, cancellationToken);
        Assert.AreEqual(AppointmentStatus.Voltooid, storedAppointment.Status);

        var invoiceLines = await DbContext.InvoiceLines.AsNoTracking()
            .Include(line => line.Invoice)
            .Where(line => line.AppointmentId == appointment.Id)
            .ToListAsync(cancellationToken);
        Assert.HasCount(1, invoiceLines);
        var invoiceLine = invoiceLines.Single();
        Assert.AreEqual(InvoiceReason.NoInsurer, invoiceLine.Invoice.Reason);
        Assert.AreEqual(InvoiceStatus.Draft, invoiceLine.Invoice.Status);
        Assert.IsNull(invoiceLine.Invoice.InvoiceNumber);
        Assert.IsNull(invoiceLine.Invoice.DueDate);
        Assert.AreEqual(treatment.Cost, invoiceLine.Amount);
        Assert.IsFalse(await DbContext.ClaimLines.AnyAsync(
            line => line.AppointmentId == appointment.Id, cancellationToken));
        Assert.IsFalse(await DbContext.EmailMessages.AnyAsync(
            message => message.InvoiceId == invoiceLine.InvoiceId, cancellationToken));
    }
}
