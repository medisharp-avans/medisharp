using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Server.Models.Enums;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration;

[TestClass]
[TestCategory("Integration")]
public class AppointmentCallNoticeApiTests : DatabaseTestBase
{
    private const string PatientName = "Jan Jansen";
    private const string SpecialistName = "Dr. De Vries";
    private const string PatientPhoneNumber = "0612345678";
    private const string CallNoticesUrl = "/api/appointments/call-notices";

    private static readonly DateTime Now = new(2027, 1, 11, 12, 0, 0);
    private static readonly DateTime AppointmentToday = Now.AddHours(2);
    private static readonly DateTime AppointmentTomorrow = Now.AddDays(1).AddHours(2);
    private static readonly DateTime RescheduledStart = new(2027, 1, 12, 10, 0, 0);

    protected override Func<DbContext, Task>? GetTestDataInitializer() => Afs04TestDataInitializer.SeedAsync;

    private static Task<ReferralTestApi> StartApiAsync() =>
        ReferralTestApi.StartAsync(timeProvider: FixedTimeProvider.AtDutchTime(Now));

    private static HttpClient StartAdministrationClient(ReferralTestApi api) =>
        api.CreateClient(UserRole.Ziekenhuismedewerker);

    private async Task SetPatientPhoneNumberAsync(string? phoneNumber)
    {
        var patientId = await AfsAppointmentsQueries.PatientIdAsync(PatientName);
        var patient = await DbContext.Patients.SingleAsync(p => p.Id == patientId);
        patient.PhoneNumber = phoneNumber;
        await DbContext.SaveChangesAsync();
    }

    private static async Task CancelAsync(HttpClient client, int appointmentId)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/appointments/{appointmentId}/cancel",
            new { confirmLateCancellation = false });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<CallNoticeResponse[]> GetCallNoticesAsync(HttpClient client)
    {
        using var response = await client.GetAsync(CallNoticesUrl);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var notices = await response.Content.ReadFromJsonAsync<CallNoticeResponse[]>();
        Assert.IsNotNull(notices);
        return notices;
    }

    [TestMethod]
    [TestCategory("AC-AFS-10_1")]
    public async Task CancelledOnOriginalAppointmentDay_WithPhoneNumber_ReturnsCallNotice()
    {
        await SetPatientPhoneNumberAsync(PatientPhoneNumber);
        await using var api = await StartApiAsync();
        using var administration = StartAdministrationClient(api);
        var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
            PatientName, SpecialistName, AppointmentToday);

        await CancelAsync(administration, appointmentId);

        var notice = (await GetCallNoticesAsync(administration)).Single();
        Assert.AreEqual(appointmentId, notice.AppointmentId);
        Assert.AreEqual(PatientPhoneNumber, notice.PhoneNumber);
        Assert.AreEqual(AppointmentToday, notice.OriginalStartTime);
        Assert.AreEqual(1, await DbContext.CallNotices.CountAsync());
    }

    [TestMethod]
    [TestCategory("AC-AFS-10_2")]
    [DataRow(null, DisplayName = "null phone number")]
    [DataRow("", DisplayName = "empty phone number")]
    [DataRow("  ", DisplayName = "whitespace phone number")]
    public async Task CancelledOnOriginalAppointmentDay_WithoutUsablePhoneNumber_CreatesNoCallNotice(
        string? phoneNumber)
    {
        await SetPatientPhoneNumberAsync(phoneNumber);
        await using var api = await StartApiAsync();
        using var administration = StartAdministrationClient(api);
        var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
            PatientName, SpecialistName, AppointmentToday);

        await CancelAsync(administration, appointmentId);

        Assert.IsEmpty(await GetCallNoticesAsync(administration));
        Assert.AreEqual(0, await DbContext.CallNotices.CountAsync());
    }

    [TestMethod]
    [TestCategory("AC-AFS-10_1")]
    public async Task CancelledOnAnotherCalendarDay_ReturnsNoCallNotice()
    {
        await SetPatientPhoneNumberAsync(PatientPhoneNumber);
        await using var api = await StartApiAsync();
        using var administration = StartAdministrationClient(api);
        var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
            PatientName, SpecialistName, AppointmentTomorrow);

        await CancelAsync(administration, appointmentId);

        Assert.IsEmpty(await GetCallNoticesAsync(administration));
        Assert.AreEqual(0, await DbContext.CallNotices.CountAsync());
    }

    [TestMethod]
    [TestCategory("AC-AFS-10_1")]
    public async Task RescheduledOnOriginalAppointmentDay_ReturnsCallNoticeForOriginalTime()
    {
        await SetPatientPhoneNumberAsync(PatientPhoneNumber);
        await using var api = await StartApiAsync();
        using var administration = StartAdministrationClient(api);
        var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
            PatientName, SpecialistName, AppointmentToday);

        using var response = await administration.PostAsJsonAsync(
            $"/api/appointments/{appointmentId}/reschedule",
            new { startTime = RescheduledStart });
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var notice = (await GetCallNoticesAsync(administration)).Single();
        Assert.AreEqual(appointmentId, notice.AppointmentId);
        Assert.AreEqual(PatientPhoneNumber, notice.PhoneNumber);
        Assert.AreEqual(AppointmentToday, notice.OriginalStartTime);
        Assert.AreEqual(1, await DbContext.CallNotices.CountAsync());
    }

    [TestMethod]
    [TestCategory("AC-AFS-10_3")]
    public async Task DismissedCallNotice_IsNoLongerReturned()
    {
        await SetPatientPhoneNumberAsync(PatientPhoneNumber);
        await using var api = await StartApiAsync();
        using var administration = StartAdministrationClient(api);
        var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
            PatientName, SpecialistName, AppointmentToday);
        await CancelAsync(administration, appointmentId);
        var notice = (await GetCallNoticesAsync(administration)).Single();

        using var response = await administration.PostAsync(
            $"{CallNoticesUrl}/{notice.Id}/dismiss", content: null);
        Assert.IsTrue(response.IsSuccessStatusCode);

        Assert.IsEmpty(await GetCallNoticesAsync(administration));
        Assert.AreEqual(0, await DbContext.CallNotices.CountAsync());
    }

    private sealed record CallNoticeResponse(
        int Id,
        int AppointmentId,
        string PhoneNumber,
        DateTime OriginalStartTime);
}
