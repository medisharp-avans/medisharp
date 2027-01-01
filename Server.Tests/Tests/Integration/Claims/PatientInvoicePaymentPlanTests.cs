using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Server.Extensions;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration.Claims;

[TestClass]
[TestCategory("DEC-04")]
[TestCategory("AC-DEC-04_2")]
public class PatientInvoicePaymentPlanTests : DatabaseTestBase
{
    private static readonly DateOnly StartDate = new(2027, 2, 1);
    private static readonly PlanData ExamplePlan = new(3, 50m, StartDate, "Betaal vóór de eerste van de maand.");
    private string _mailDirectory = null!;

    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    [TestInitialize]
    public void CreateMailDirectory() =>
        _mailDirectory = Directory.CreateTempSubdirectory("MediSharp-payment-plan-mail-").FullName;

    [TestCleanup]
    public void CleanMailDirectory()
    {
        foreach (var file in Directory.EnumerateFiles(_mailDirectory))
            File.Delete(file);
        Directory.Delete(_mailDirectory);
    }

    [TestMethod]
    [DataRow(InvoiceStatus.Draft, null)]
    [DataRow(InvoiceStatus.Open, "Betaal vóór de eerste van de maand.")]
    public async Task StorePlan_ReopensTheSavedArrangementForTheSameInvoice(InvoiceStatus status, string? terms)
    {
        var id = await InvoiceTestData.CreateAsync(DbContext, status);
        var otherId = await InvoiceTestData.CreateAsync(DbContext, status);
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        var plan = ExamplePlan with { Terms = terms };

        using var saved = await admin.PutAsJsonAsync(PlanUrl(id), plan);
        Assert.AreEqual(HttpStatusCode.NoContent, saved.StatusCode, await saved.Content.ReadAsStringAsync());
        Assert.AreEqual(plan, await admin.GetFromJsonAsync<PlanData>(PlanUrl(id)));
        using var other = await admin.GetAsync(PlanUrl(otherId));
        Assert.AreEqual(HttpStatusCode.NoContent, other.StatusCode);

        var overviewUrl = status == InvoiceStatus.Open ? "/api/invoices/sent" : "/api/invoices/drafts";
        var overview = await admin.GetFromJsonAsync<PagedResult<InvoiceOverviewDTO>>(overviewUrl);
        Assert.IsNotNull(overview);
        Assert.IsTrue(overview.Items.Single(invoice => invoice.Id == id).HasPaymentPlan);
        Assert.IsFalse(overview.Items.Single(invoice => invoice.Id == otherId).HasPaymentPlan);

        var stored = await DbContext.PaymentPlans.AsNoTracking().SingleAsync();
        Assert.AreEqual(id, stored.InvoiceId);
        Assert.AreEqual(terms, stored.Terms);
        var mailCount = status == InvoiceStatus.Open ? 1 : 0;
        Assert.AreEqual(mailCount, await DbContext.EmailMessages.CountAsync());
        Assert.HasCount(mailCount, Directory.GetFiles(_mailDirectory, "*.eml"));
    }

    [TestMethod]
    public async Task StorePlan_ReplacesTheValuesInTheOneArrangement()
    {
        var id = await InvoiceTestData.CreateAsync(DbContext, InvoiceStatus.Open);
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);

        using var first = await admin.PutAsJsonAsync(PlanUrl(id), ExamplePlan);
        Assert.AreEqual(HttpStatusCode.NoContent, first.StatusCode, await first.Content.ReadAsStringAsync());
        var originalId = await DbContext.PaymentPlans.Select(p => p.Id).SingleAsync();
        var updated = new PlanData(2, 75m, StartDate.AddDays(1), null);
        using var replacement = await admin.PutAsJsonAsync(PlanUrl(id), updated);
        Assert.AreEqual(HttpStatusCode.NoContent, replacement.StatusCode, await replacement.Content.ReadAsStringAsync());

        Assert.AreEqual(updated, await admin.GetFromJsonAsync<PlanData>(PlanUrl(id)));
        Assert.AreEqual(originalId, await DbContext.PaymentPlans.Select(p => p.Id).SingleAsync());
        Assert.HasCount(1, Directory.GetFiles(_mailDirectory, "*.eml"));
    }

    [TestMethod]
    public async Task StorePlan_RejectsAmountsThatDoNotExactlyCoverTheInvoice()
    {
        var id = await InvoiceTestData.CreateAsync(DbContext);
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        using var response = await admin.PutAsJsonAsync(PlanUrl(id), ExamplePlan with { InstallmentAmount = 49.99m });
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, await response.Content.ReadAsStringAsync());
        Assert.IsFalse(await DbContext.PaymentPlans.AnyAsync());
    }

    [TestMethod]
    [DataRow(InvoiceStatus.Paid, InvoiceReason.NoInsurer)]
    [DataRow(InvoiceStatus.Sending, InvoiceReason.NoInsurer)]
    [DataRow(InvoiceStatus.Draft, InvoiceReason.NotReimbursed)]
    public async Task StorePlan_RejectsAnInvoiceOutsideTheWorkflow(InvoiceStatus status, InvoiceReason reason)
    {
        var id = await InvoiceTestData.CreateAsync(DbContext, status, reason);
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        using var response = await admin.PutAsJsonAsync(PlanUrl(id), ExamplePlan);

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
        Assert.IsFalse(await DbContext.PaymentPlans.AnyAsync());
    }

    [TestMethod]
    [DataRow("numberOfInstallments")]
    [DataRow("installmentAmount")]
    [DataRow("startDate")]
    public async Task StorePlan_RequiresTheThreeRequiredFields(string omittedField)
    {
        var id = await InvoiceTestData.CreateAsync(DbContext);
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        var request = new Dictionary<string, object?>
        {
            ["numberOfInstallments"] = ExamplePlan.NumberOfInstallments,
            ["installmentAmount"] = ExamplePlan.InstallmentAmount,
            ["startDate"] = ExamplePlan.StartDate
        };
        request.Remove(omittedField);

        using var response = await admin.PutAsJsonAsync(PlanUrl(id), request);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, await response.Content.ReadAsStringAsync());
        Assert.IsFalse(await DbContext.PaymentPlans.AnyAsync());
    }

    [TestMethod]
    public async Task ReadAndStorePlan_RequireTheAdministrationRole()
    {
        var id = await InvoiceTestData.CreateAsync(DbContext);
        await using var api = await StartApiAsync();
        using var patient = api.CreateClient(UserRole.Patient);
        using var read = await patient.GetAsync(PlanUrl(id));
        using var write = await patient.PutAsJsonAsync(PlanUrl(id), ExamplePlan);

        Assert.AreEqual(HttpStatusCode.Forbidden, read.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.IsFalse(await DbContext.PaymentPlans.AnyAsync());
    }

    [TestMethod]
    public async Task ReadAndStorePlan_WithFeatureDisabled_AreUnavailable()
    {
        var id = await InvoiceTestData.CreateAsync(DbContext);
        await using var api = await StartApiAsync(invoicingEnabled: false);
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        using var read = await admin.GetAsync(PlanUrl(id));
        using var write = await admin.PutAsJsonAsync(PlanUrl(id), ExamplePlan);

        Assert.AreEqual(HttpStatusCode.NotFound, read.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, write.StatusCode);
        Assert.IsFalse(await DbContext.PaymentPlans.AnyAsync());
    }

    private static string PlanUrl(int id) => $"/api/invoices/{id}/payment-plan";

    private Task<ReferralTestApi> StartApiAsync(bool invoicingEnabled = true) =>
        ReferralTestApi.StartAsync(settings: new Dictionary<string, string?>
        {
            [$"{FeatureFlags.SectionName}:{Feature.PatientInvoicing}"] = invoicingEnabled.ToString(),
            ["SMTP:PickupDirectory"] = _mailDirectory
        });

    private sealed record PlanData(int NumberOfInstallments, decimal InstallmentAmount, DateOnly StartDate, string? Terms);
}
