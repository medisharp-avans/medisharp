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
        var drafts = await admin.GetFromJsonAsync<PagedResult<InvoiceDraftDTO>>("/api/invoices/drafts");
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
        Assert.IsEmpty((await admin.GetFromJsonAsync<PagedResult<InvoiceDraftDTO>>("/api/invoices/drafts"))!.Items);

        var eml = await File.ReadAllTextAsync(Directory.GetFiles(_mailDirectory, "*.eml").Single());
        StringAssert.Contains(eml, Recipient);
        StringAssert.Contains(eml, $"{invoice.InvoiceNumber}.pdf");
        var encodedPdf = Regex.Match(eml,
            @"Content-Type: application/pdf[^\r\n]*(?:\r?\n(?!\r?\n)[^\r\n]*)*\r?\n\r?\n([a-zA-Z0-9+/=\r\n]+)",
            RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)).Groups[1].Value;
        using var pdf = PdfDocument.Open(Convert.FromBase64String(encodedPdf));
        var text = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        StringAssert.Contains(text, "Patiëntnota");
        StringAssert.Contains(text, "Jan Jansen");
        StringAssert.Contains(text, invoice.InvoiceNumber!);
        StringAssert.Contains(text, invoice.DueDate!.Value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture));
        StringAssert.Contains(text, "150,00");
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
        ReferralTestApi.StartAsync(configurationOverrides: new Dictionary<string, string?>
        {
            [$"{FeatureFlags.SectionName}:{Feature.PatientInvoicing}"] = enabled.ToString(),
            ["SMTP:PickupDirectory"] = pickup ?? _mailDirectory
        });

    private static Task<HttpResponseMessage> ConfirmAsync(HttpClient client, int id, string email = Recipient) =>
        client.PostAsJsonAsync($"/api/invoices/{id}/send", new SendPatientInvoiceRequestDTO(email));

    private async Task<int> CreateDraftAsync()
    {
        var patient = await DbContext.Patients.Include(p => p.User).SingleAsync(p => p.Bsn == "111222333");
        patient.User!.Email = Recipient;
        patient.EncryptedPolicyNumber = null;
        var specialist = await DbContext.Specialists.SingleAsync(s => s.Specialism == Specialism.Cardiologie);
        var start = DateTime.UtcNow.Date.AddDays(-1).AddHours(10);
        var invoice = new Invoice
        {
            Status = InvoiceStatus.Draft,
            Reason = InvoiceReason.NoInsurer,
            InvoiceDateTime = start,
            InvoiceLines = [new InvoiceLine
            {
                Amount = 150m,
                Appointment = new Appointment
                {
                    PatientId = patient.Id,
                    SpecialistId = specialist.Id,
                    Status = AppointmentStatus.Voltooid,
                    StartTime = start,
                    EndTime = start.AddMinutes(30),
                    TreatmentCode = "ABC123"
                }
            }]
        };
        DbContext.Invoices.Add(invoice);
        if (!await DbContext.AdministrationEmployee.AnyAsync())
            DbContext.Add(new AdministrationEmployee
            {
                User = TestDbInitializer.CreateUser("Sanne", "Testpersoon", "dec04-staff@example.test",
                    UserRole.Administratiemedewerker)
            });
        await DbContext.SaveChangesAsync();
        return invoice.Id;
    }
}
