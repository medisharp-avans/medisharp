using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Server.Extensions;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Server.Tests.Tests.Integration.Claims;

[TestClass]
[TestCategory("DEC-04")]
public class PatientInvoiceDeliveryTests : DatabaseTestBase
{
    private const string Recipient = "dec04-patient@example.test";
    private string _mailDirectory = null!;

    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    [TestInitialize]
    public void CreateMailDirectory() =>
        _mailDirectory = Directory.CreateTempSubdirectory("MediSharp-invoice-mail-").FullName;

    [TestCleanup]
    public void CleanMailDirectory()
    {
        foreach (var file in Directory.EnumerateFiles(_mailDirectory))
            File.Delete(file);
        Directory.Delete(_mailDirectory);
    }

    [TestMethod]
    public async Task ConfirmDraft_SendsOnePdfAndFinalisesTheSameInvoice()
    {
        var id = await CreateDraftAsync();
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        var drafts = await admin.GetFromJsonAsync<PagedResult<InvoiceOverviewDTO>>("/api/invoices/drafts");
        Assert.IsNotNull(drafts);
        var draft = drafts.Items.Single();
        Assert.AreEqual(id, draft.Id);
        Assert.AreEqual(Recipient, draft.RecipientEmail);
        Assert.AreEqual("Jan Jansen", draft.PatientName);
        Assert.AreEqual(150m, draft.Amount);
        Assert.IsEmpty(Directory.GetFiles(_mailDirectory));

        var responses = await Task.WhenAll(ConfirmAsync(admin, id), ConfirmAsync(admin, id));
        using var first = responses[0];
        using var second = responses[1];
        CollectionAssert.AreEquivalent(new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict },
            new[] { first.StatusCode, second.StatusCode },
            $"First: {await first.Content.ReadAsStringAsync()}. Second: {await second.Content.ReadAsStringAsync()}.");

        await using var db = TestDatabase.CreateDbContext();
        var invoice = await db.Invoices.SingleAsync(i => i.Id == id);
        var sentDate = DateOnly.FromDateTime(ConvertDateTimeTo.DutchTime(invoice.InvoiceDateTime));
        Assert.AreEqual(InvoiceStatus.Open, invoice.Status);
        Assert.AreEqual($"NOTA-{sentDate.Year:D4}-{id:D6}", invoice.InvoiceNumber);
        Assert.AreEqual(sentDate.AddDays(30), invoice.DueDate);
        Assert.AreEqual(Recipient, (await db.EmailMessages.SingleAsync(e => e.InvoiceId == id && e.Type == EmailType.Invoice)).RecipientEmail);
        Assert.HasCount(1, await db.Invoices.ToListAsync());
        Assert.IsEmpty((await admin.GetFromJsonAsync<PagedResult<InvoiceOverviewDTO>>("/api/invoices/drafts"))!.Items);

        var eml = await File.ReadAllTextAsync(Directory.GetFiles(_mailDirectory, "*.eml").Single());
        StringAssert.Contains(eml, Recipient);
        StringAssert.Contains(eml, $"{invoice.InvoiceNumber}.pdf");
        var text = ExtractPdfText(eml);
        StringAssert.Contains(text, "Patiëntnota");
        StringAssert.Contains(text, "Jan Jansen");
        StringAssert.Contains(text, invoice.InvoiceNumber!);
        StringAssert.Contains(text, invoice.DueDate!.Value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture));
        StringAssert.Contains(text, "150,00");
        Assert.IsFalse(text.Contains("Betalingsregeling", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task SearchInvoices_FiltersByPatientAndPaymentStatusBeforePaging()
    {
        var paid = await InvoiceTestData.CreateAsync(DbContext, InvoiceStatus.Paid);
        var open = await InvoiceTestData.CreateAsync(DbContext, InvoiceStatus.Open);
        var draft = await CreateDraftAsync();
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);

        using var paidResponse = await admin.PostAsJsonAsync("/api/invoices/search",
            new { sent = true, search = " Jan Jansen ", status = "Paid", page = 2, pageSize = 1 });
        paidResponse.EnsureSuccessStatusCode();
        var paidPage = (await paidResponse.Content.ReadFromJsonAsync<PagedResult<InvoiceOverviewDTO>>())!;
        Assert.AreEqual(1, paidPage.Page);
        Assert.AreEqual(1, paidPage.TotalCount);
        Assert.AreEqual(paid, paidPage.Items.Single().Id);

        using var openResponse = await admin.PostAsJsonAsync("/api/invoices/search",
            new { sent = true, search = "Jansen", status = "Open" });
        openResponse.EnsureSuccessStatusCode();
        Assert.AreEqual(open, (await openResponse.Content.ReadFromJsonAsync<PagedResult<InvoiceOverviewDTO>>())!.Items.Single().Id);

        using var noMatch = await admin.PostAsJsonAsync("/api/invoices/search",
            new { sent = true, search = "Onbekende Testpatiënt", status = "Open" });
        noMatch.EnsureSuccessStatusCode();
        Assert.IsEmpty((await noMatch.Content.ReadFromJsonAsync<PagedResult<InvoiceOverviewDTO>>())!.Items);

        using var draftsResponse = await admin.PostAsJsonAsync("/api/invoices/search", new { search = "Jan Jansen" });
        draftsResponse.EnsureSuccessStatusCode();
        Assert.AreEqual(draft, (await draftsResponse.Content.ReadFromJsonAsync<PagedResult<InvoiceOverviewDTO>>())!.Items.Single().Id);
    }

    [TestMethod]
    [DataRow(8, 3, "08-02-2027", "08-03-2027", "08-04-2027", "50,00")]
    [DataRow(31, 3, "28-02-2027", "31-03-2027", "30-04-2027", "50,00")]
    [DataRow(8, 50, "08-02-2027", "08-03-2027", "08-03-2031", "3,00")]
    public async Task ConfirmDraft_WithPaymentPlan_SendsTheMonthlyScheduleOnThePdf(
        int startDay, int installments, string firstDueDate, string secondDueDate, string lastDueDate, string formattedAmount)
    {
        var id = await CreateDraftAsync();
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        using var save = await admin.PutAsJsonAsync($"/api/invoices/{id}/payment-plan", new SavePaymentPlanRequestDTO
        {
            NumberOfInstallments = installments,
            InstallmentAmount = 150m / installments,
            StartDate = new DateOnly(2027, 1, startDay)
        });
        Assert.AreEqual(HttpStatusCode.NoContent, save.StatusCode, await save.Content.ReadAsStringAsync());

        using var send = await ConfirmAsync(admin, id);
        Assert.AreEqual(HttpStatusCode.NoContent, send.StatusCode, await send.Content.ReadAsStringAsync());

        var eml = await File.ReadAllTextAsync(Directory.GetFiles(_mailDirectory, "*.eml").Single());
        var text = ExtractPdfText(eml);
        StringAssert.Contains(text, "Betalingsregeling");
        StringAssert.Contains(text, "U mag het resterende bedrag ook eerder in één keer betalen.");
        Assert.IsFalse(text.Contains("Vervaldatum", StringComparison.Ordinal));
        StringAssert.Matches(text, new Regex($@"1\s*{firstDueDate}\s*€\s*{formattedAmount}", RegexOptions.None, TimeSpan.FromSeconds(1)));
        StringAssert.Matches(text, new Regex($@"2\s*{secondDueDate}\s*€\s*{formattedAmount}", RegexOptions.None, TimeSpan.FromSeconds(1)));
        StringAssert.Matches(text, new Regex($@"{installments}\s*{lastDueDate}\s*€\s*{formattedAmount}", RegexOptions.None, TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    public async Task FirstPaymentPlanAfterSending_EmailsTheScheduleForTheSameInvoiceOnce()
    {
        var id = await CreateDraftAsync();
        await using var api = await StartApiAsync();
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        using var sent = await ConfirmAsync(admin, id);
        sent.EnsureSuccessStatusCode();
        var original = await DbContext.Invoices.AsNoTracking().SingleAsync(i => i.Id == id);
        var plan = new SavePaymentPlanRequestDTO
        {
            NumberOfInstallments = 3,
            InstallmentAmount = 50m,
            StartDate = new DateOnly(2027, 1, 8)
        };
        var url = $"/api/invoices/{id}/payment-plan";
        var responses = await Task.WhenAll(admin.PutAsJsonAsync(url, plan), admin.PutAsJsonAsync(url, plan));
        using var first = responses[0];
        using var second = responses[1];
        Assert.AreEqual(HttpStatusCode.NoContent, first.StatusCode, await first.Content.ReadAsStringAsync());
        Assert.AreEqual(HttpStatusCode.NoContent, second.StatusCode, await second.Content.ReadAsStringAsync());

        var files = Directory.GetFiles(_mailDirectory, "*.eml");
        Assert.HasCount(2, files);
        var messages = await Task.WhenAll(files.Select(path => File.ReadAllTextAsync(path)));
        var attachment = messages.Select(ExtractPdfText).Single(text => text.Contains("Betalingsregeling", StringComparison.Ordinal));
        StringAssert.Contains(attachment, original.InvoiceNumber!);
        var originalDate = DateOnly.FromDateTime(ConvertDateTimeTo.DutchTime(original.InvoiceDateTime));
        StringAssert.Contains(attachment, originalDate.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture));
        StringAssert.Contains(attachment, "08-02-2027");
        StringAssert.Contains(attachment, "08-03-2027");
        StringAssert.Contains(attachment, "08-04-2027");
        StringAssert.Contains(attachment, "50,00");
        StringAssert.Contains(attachment, "U mag het resterende bedrag ook eerder in één keer betalen.");

        var log = await DbContext.EmailMessages.AsNoTracking().Where(message => message.InvoiceId == id)
            .OrderBy(message => message.Id).ToListAsync();
        Assert.HasCount(2, log);
        Assert.AreEqual(Recipient, log[1].RecipientEmail);
        Assert.AreEqual("Uw betalingsregeling van De Zachte Heelmeesters", log[1].Subject);
        var after = await DbContext.Invoices.AsNoTracking().SingleAsync(i => i.Id == id);
        Assert.AreEqual(original.InvoiceNumber, after.InvoiceNumber);
        Assert.AreEqual(original.DueDate, after.DueDate);
        Assert.AreEqual(InvoiceStatus.Open, after.Status);
    }

    [TestMethod]
    public async Task PaymentPlanMailFailure_AllowsRetryingTheFirstSave()
    {
        var id = await InvoiceTestData.CreateAsync(DbContext, InvoiceStatus.Open, recipientEmail: Recipient);
        var url = $"/api/invoices/{id}/payment-plan";
        var plan = new SavePaymentPlanRequestDTO
        {
            NumberOfInstallments = 3,
            InstallmentAmount = 50m,
            StartDate = new DateOnly(2027, 1, 8)
        };
        var blockedPickup = Path.Combine(_mailDirectory, "blocked");
        await File.WriteAllTextAsync(blockedPickup, "");
        await using (var failingApi = await StartApiAsync(blockedPickup))
        {
            using var admin = failingApi.CreateClient(UserRole.Administratiemedewerker);
            using var result = await admin.PutAsJsonAsync(url, plan);
            Assert.AreEqual(HttpStatusCode.ServiceUnavailable, result.StatusCode, await result.Content.ReadAsStringAsync());
        }

        Assert.IsFalse(await DbContext.PaymentPlans.AsNoTracking().AnyAsync());
        Assert.IsFalse(await DbContext.EmailMessages.AsNoTracking().AnyAsync());

        await using var api = await StartApiAsync();
        using var retryAdmin = api.CreateClient(UserRole.Administratiemedewerker);
        using var retry = await retryAdmin.PutAsJsonAsync(url, plan);
        Assert.AreEqual(HttpStatusCode.NoContent, retry.StatusCode, await retry.Content.ReadAsStringAsync());
        Assert.HasCount(1, Directory.GetFiles(_mailDirectory, "*.eml"));
    }

    [TestMethod]
    public async Task MailFailure_KeepsTheSameDraftAvailableForRetry()
    {
        var id = await CreateDraftAsync();
        var blockedPickup = Path.Combine(_mailDirectory, "blocked");
        await File.WriteAllTextAsync(blockedPickup, "");
        await using (var failingApi = await StartApiAsync(blockedPickup))
        {
            using var admin = failingApi.CreateClient(UserRole.Administratiemedewerker);
            using var result = await ConfirmAsync(admin, id);
            Assert.AreEqual(HttpStatusCode.ServiceUnavailable, result.StatusCode, await result.Content.ReadAsStringAsync());
        }

        await using var db = TestDatabase.CreateDbContext();
        var draft = await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == id);
        Assert.AreEqual(InvoiceStatus.Draft, draft.Status);
        Assert.IsNull(draft.InvoiceNumber);
        Assert.IsNull(draft.DueDate);
        Assert.IsFalse(await db.EmailMessages.AnyAsync(e => e.InvoiceId == id));

        await using var api = await StartApiAsync();
        using var retryAdmin = api.CreateClient(UserRole.Administratiemedewerker);
        using var retry = await ConfirmAsync(retryAdmin, id);
        Assert.AreEqual(HttpStatusCode.NoContent, retry.StatusCode, await retry.Content.ReadAsStringAsync());
        Assert.HasCount(1, Directory.GetFiles(_mailDirectory, "*.eml"));
    }

    [TestMethod]
    public async Task ChangedRecipientOrWrongRole_CannotSendTheInvoice()
    {
        var id = await CreateDraftAsync();
        await using var api = await StartApiAsync();
        using var patient = api.CreateClient(UserRole.Patient);
        using var forbidden = await ConfirmAsync(patient, id);
        Assert.AreEqual(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        using var changed = await ConfirmAsync(admin, id, "old-address@example.test");
        Assert.AreEqual(HttpStatusCode.Conflict, changed.StatusCode);
        StringAssert.Contains(await changed.Content.ReadAsStringAsync(), "Het e-mailadres is gewijzigd.");
        using var invalid = await ConfirmAsync(admin, id, "ongeldig");
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.IsEmpty(Directory.GetFiles(_mailDirectory));
        Assert.AreEqual(InvoiceStatus.Draft, (await DbContext.Invoices.AsNoTracking().SingleAsync()).Status);
    }

    [TestMethod]
    public async Task FeatureDisabled_BlocksReviewAndSending()
    {
        var id = await CreateDraftAsync();
        await using var api = await StartApiAsync(enabled: false);
        using var admin = api.CreateClient(UserRole.Administratiemedewerker);
        using var list = await admin.GetAsync("/api/invoices/drafts");
        using var send = await ConfirmAsync(admin, id);
        Assert.AreEqual(HttpStatusCode.NotFound, list.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, send.StatusCode);
        Assert.IsEmpty(Directory.GetFiles(_mailDirectory));
    }

    private Task<ReferralTestApi> StartApiAsync(string? pickup = null, bool enabled = true) =>
        ReferralTestApi.StartAsync(settings: new Dictionary<string, string?>
        {
            [$"{FeatureFlags.SectionName}:{Feature.PatientInvoicing}"] = enabled.ToString(),
            ["SMTP:PickupDirectory"] = pickup ?? _mailDirectory
        });

    private static Task<HttpResponseMessage> ConfirmAsync(HttpClient client, int id, string email = Recipient) =>
        client.PostAsJsonAsync($"/api/invoices/{id}/send", new SendPatientInvoiceRequestDTO(email));

    private static string ExtractPdfText(string eml)
    {
        var encodedPdf = Regex.Match(eml,
            @"Content-Type: application/pdf[^\r\n]*(?:\r?\n(?!\r?\n)[^\r\n]*)*\r?\n\r?\n([a-zA-Z0-9+/=\r\n]+)",
            RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)).Groups[1].Value;
        using var pdf = PdfDocument.Open(Convert.FromBase64String(encodedPdf));
        return string.Join('\n', pdf.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
    }

    private Task<int> CreateDraftAsync() => InvoiceTestData.CreateAsync(DbContext, recipientEmail: Recipient);
}
