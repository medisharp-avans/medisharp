using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Server.Extensions;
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
        var appointment = await CreateAppointmentAsync(DateTime.UtcNow.Date.AddDays(-1).AddHours(10), insured: false);

        await using var api = await ReferralTestApi.StartAsync();
        using var client = api.CreateClient(UserRole.Specialist, appointment.Specialist.UserId);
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

        await AssertDraftInvoiceAsync(appointment, InvoiceReason.NoInsurer);
    }

    [TestMethod]
    [TestCategory("AC-DEC-04_3")]
    public async Task CancelLate_RequiresConfirmationThenPreparesDraftAtTreatmentPrice()
    {
        var cancellationToken = TestContext.CancellationToken;
        var appointment = await CreateAppointmentAsync(DateTime.UtcNow.AddHours(3), insured: true);
        await using var api = await StartCancellationApiAsync();
        using var client = api.CreateClient(UserRole.Patient, appointment.Patient.UserId);
        var url = $"/api/appointments/{appointment.Id}/cancel";

        using var unconfirmed = await client.PostAsJsonAsync(url, new CancelAppointmentRequestDTO(), cancellationToken);
        Assert.AreEqual(HttpStatusCode.Conflict, unconfirmed.StatusCode);
        Assert.IsFalse(await DbContext.InvoiceLines.AnyAsync(line => line.AppointmentId == appointment.Id, cancellationToken));

        using var confirmed = await client.PostAsJsonAsync(url,
            new CancelAppointmentRequestDTO { ConfirmLateCancellation = true }, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, confirmed.StatusCode, await confirmed.Content.ReadAsStringAsync(cancellationToken));

        var cancelled = await DbContext.Appointments.AsNoTracking().SingleAsync(a => a.Id == appointment.Id, cancellationToken);
        Assert.AreEqual(AppointmentStatus.TeLaatGeannuleerd, cancelled.Status);
        Assert.IsTrue(cancelled.IsLateCancellation);
        await AssertDraftInvoiceAsync(appointment, InvoiceReason.LateCancellation);
    }

    [TestMethod]
    [TestCategory("AC-DEC-04_5")]
    public async Task CancelOnTime_DoesNotPrepareAnInvoice()
    {
        var cancellationToken = TestContext.CancellationToken;
        var appointment = await CreateAppointmentAsync(DateTime.UtcNow.AddHours(48), insured: true);
        await using var api = await StartCancellationApiAsync();
        using var client = api.CreateClient(UserRole.Patient, appointment.Patient.UserId);
        // Even a confirmation in the request must not turn a timely cancellation into a late one.
        using var response = await client.PostAsJsonAsync($"/api/appointments/{appointment.Id}/cancel",
            new CancelAppointmentRequestDTO { ConfirmLateCancellation = true }, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));

        var cancelled = await DbContext.Appointments.AsNoTracking().SingleAsync(a => a.Id == appointment.Id, cancellationToken);
        Assert.AreEqual(AppointmentStatus.Geannuleerd, cancelled.Status);
        Assert.IsFalse(cancelled.IsLateCancellation);
        Assert.IsFalse(await DbContext.InvoiceLines.AnyAsync(line => line.AppointmentId == appointment.Id, cancellationToken));
    }

    [TestMethod]
    public async Task CancelLate_InvoicingDisabled_DoesNotPrepareAnInvoice()
    {
        var cancellationToken = TestContext.CancellationToken;
        var appointment = await CreateAppointmentAsync(DateTime.UtcNow.AddHours(3), insured: true);
        await using var api = await StartCancellationApiAsync(invoicingEnabled: false);
        using var client = api.CreateClient(UserRole.Patient, appointment.Patient.UserId);
        using var response = await client.PostAsJsonAsync($"/api/appointments/{appointment.Id}/cancel",
            new CancelAppointmentRequestDTO { ConfirmLateCancellation = true }, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));

        var cancelled = await DbContext.Appointments.AsNoTracking().SingleAsync(a => a.Id == appointment.Id, cancellationToken);
        Assert.AreEqual(AppointmentStatus.TeLaatGeannuleerd, cancelled.Status);
        Assert.IsFalse(await DbContext.InvoiceLines.AnyAsync(line => line.AppointmentId == appointment.Id, cancellationToken));
    }

    private static Task<ReferralTestApi> StartCancellationApiAsync(bool invoicingEnabled = true) =>
        ReferralTestApi.StartAsync(configurationOverrides: new Dictionary<string, string?>
        {
            [$"{FeatureFlags.SectionName}:{Feature.PatientInvoicing}"] = invoicingEnabled.ToString(),
            [$"{FeatureFlags.SectionName}:{Feature.AppointmentCancel}"] = "true",
            [$"{FeatureFlags.SectionName}:{Feature.AppointmentNotifications}"] = "false"
        });

    private async Task<Appointment> CreateAppointmentAsync(DateTime start, bool insured)
    {
        var cancellationToken = TestContext.CancellationToken;
        var patient = await DbContext.Patients.SingleAsync(p => p.Bsn == "111222333", cancellationToken);
        if (!insured)
            patient.EncryptedPolicyNumber = null;

        var specialist = await DbContext.Specialists.SingleAsync(s => s.Specialism == Specialism.Cardiologie, cancellationToken);
        var treatment = await DbContext.TreatmentCodes.SingleAsync(t => t.Code == "ABC123", cancellationToken);
        var appointment = new Appointment
        {
            Patient = patient,
            Specialist = specialist,
            TreatmentCodeDetails = treatment,
            StartTime = start,
            EndTime = start.AddMinutes(treatment.DurationInQuarters * 15),
            Status = AppointmentStatus.Ingepland
        };
        DbContext.Appointments.Add(appointment);
        await DbContext.SaveChangesAsync(cancellationToken);
        return appointment;
    }

    private async Task AssertDraftInvoiceAsync(Appointment appointment, InvoiceReason reason)
    {
        var cancellationToken = TestContext.CancellationToken;
        var invoiceLines = await DbContext.InvoiceLines.AsNoTracking()
            .Include(line => line.Invoice)
            .Where(line => line.AppointmentId == appointment.Id)
            .ToListAsync(cancellationToken);
        Assert.HasCount(1, invoiceLines);
        var invoiceLine = invoiceLines.Single();
        Assert.AreEqual(reason, invoiceLine.Invoice.Reason);
        Assert.AreEqual(InvoiceStatus.Draft, invoiceLine.Invoice.Status);
        Assert.IsNull(invoiceLine.Invoice.InvoiceNumber);
        Assert.IsNull(invoiceLine.Invoice.DueDate);
        Assert.AreEqual(appointment.TreatmentCodeDetails.Cost, invoiceLine.Amount);
        Assert.IsFalse(await DbContext.ClaimLines.AnyAsync(
            line => line.AppointmentId == appointment.Id, cancellationToken));
        Assert.IsFalse(await DbContext.EmailMessages.AnyAsync(
            message => message.InvoiceId == invoiceLine.InvoiceId, cancellationToken));
    }
}
