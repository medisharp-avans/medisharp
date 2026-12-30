using System.Net;
using Microsoft.EntityFrameworkCore;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration;

[TestClass]
[TestCategory("Integration")]
public class PlanningScheduleAuthorizationTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() =>
        new BaseTestDataInitializer().SeedAsync;

    [TestMethod]
    public async Task GetSpecialistSchedule_AllowsHospitalStaffAndRejectsOtherRoles()
    {
        await using var api = await ReferralTestApi.StartAsync();
        var specialistId = await DbContext.Specialists
            .OrderBy(specialist => specialist.Id)
            .Select(specialist => specialist.Id)
            .FirstAsync();
        var url = $"/api/planning/schedule/specialist/{specialistId}?startDate=2027-01-01&endDate=2027-01-31";

        using var hospitalStaff = api.CreateClient(UserRole.Ziekenhuismedewerker);
        using var specialist = api.CreateClient(UserRole.Specialist);
        using var patient = api.CreateClient(UserRole.Patient);
        using var anonymous = api.CreateClient();

        using var allowed = await hospitalStaff.GetAsync(url);
        using var specialistDenied = await specialist.GetAsync(url);
        using var patientDenied = await patient.GetAsync(url);
        using var anonymousDenied = await anonymous.GetAsync(url);

        Assert.AreEqual(HttpStatusCode.OK, allowed.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, specialistDenied.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, patientDenied.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, anonymousDenied.StatusCode);
    }

    [TestMethod]
    public async Task GetSpecialistSchedule_PeriodeLangerDan62Dagen_GeeftBadRequest()
    {
        await using var api = await ReferralTestApi.StartAsync();
        var specialistId = await DbContext.Specialists
            .OrderBy(specialist => specialist.Id)
            .Select(specialist => specialist.Id)
            .FirstAsync();
        var url = $"/api/planning/schedule/specialist/{specialistId}?startDate=2027-01-01&endDate=2027-03-05";

        using var hospitalStaff = api.CreateClient(UserRole.Ziekenhuismedewerker);
        using var response = await hospitalStaff.GetAsync(url);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task GetSpecialistSchedule_OnbekendeSpecialist_GeeftNotFound()
    {
        await using var api = await ReferralTestApi.StartAsync();
        var maxSpecialistId = await DbContext.Specialists
            .Select(specialist => (int?)specialist.Id)
            .MaxAsync() ?? 0;
        var url = $"/api/planning/schedule/specialist/{maxSpecialistId + 999}?startDate=2027-01-01&endDate=2027-01-31";

        using var hospitalStaff = api.CreateClient(UserRole.Ziekenhuismedewerker);
        using var response = await hospitalStaff.GetAsync(url);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task SearchSpecialists_ZonderToken_GeeftUnauthorized()
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/api/planning/search/specialists?specialism=KNO");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
