using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration.GeneralPractitionerPortal;

[TestClass]
[TestCategory("Integration")]
public class ReferralUploadTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    private const string UploadUrl = "/api/referrals/with-attachments";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "MediSharp-referral-upload-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void CleanAttachments()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    [TestMethod]
    [DataRow("pdf", "application/pdf")]
    [DataRow("jpg", "image/jpeg")]
    [DataRow("jpeg", "image/jpeg")]
    [DataRow("png", "image/png")]
    public async Task ValidFileIsLinkedToTheReferral(string format, string mediaType)
    {
        await using var api = await ReferralTestApi.StartAsync(attachmentPath: _directory);
        using var gp = api.CreateClient(UserRole.Huisarts);
        var bytes = Afs01ReferralTestData.FileBytes(format);
        var preferredSpecialistId = await DbContext.Specialists
            .Where(specialist => specialist.Specialism == Specialism.KNO)
            .OrderBy(specialist => specialist.Id)
            .Select(specialist => specialist.Id)
            .FirstAsync();
        var request = Afs01ReferralTestData.Valid() with { PreferredSpecialistId = preferredSpecialistId };
        using var form = Afs01ReferralTestData.Upload($"test.{format}", bytes, request);
        using var response = await gp.PostAsync(UploadUrl, form);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);

        var stored = await DbContext.Attachments.Include(attachment => attachment.Referral).SingleAsync();
        Assert.IsNotNull(stored.Referral);
        Assert.AreEqual("Z0005", stored.Referral.TreatmentCode);
        Assert.AreEqual(preferredSpecialistId, stored.Referral.PreferredSpecialistId);
        Assert.AreEqual(mediaType, stored.ContentType);
        CollectionAssert.AreEqual(bytes, await File.ReadAllBytesAsync(Path.Combine(_directory, stored.StorageKey)));
    }

    [TestMethod]
    [DataRow("root/test.pdf", "pdf")]
    [DataRow("root\\test.pdf", "pdf")]
    [DataRow("root:test.pdf", "pdf")]
    [DataRow("test.pdf", "invalid")]
    public async Task InvalidFileRollsBackTheWholeSubmission(string fileName, string format)
    {
        await using var api = await ReferralTestApi.StartAsync(attachmentPath: _directory);
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var form = Afs01ReferralTestData.Upload(fileName, Afs01ReferralTestData.FileBytes(format));
        form.Add(new ByteArrayContent(Afs01ReferralTestData.FileBytes("pdf")), "attachments", "valid.pdf");
        using var response = await gp.PostAsync(UploadUrl, form);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        await VerifyNothingSavedAsync(expectedReferrals: 2);
    }

    [TestMethod]
    public async Task ConflictingBsnAlsoDiscardsUploadedFiles()
    {
        await using var api = await ReferralTestApi.StartAsync(attachmentPath: _directory);
        using var gp = api.CreateClient(UserRole.Huisarts);
        var patient = Afs01ReferralTestData.Valid();
        using var first = await gp.PostAsJsonAsync("/api/referrals", patient);
        Assert.AreEqual(HttpStatusCode.Created, first.StatusCode);
        using var form = Afs01ReferralTestData.Upload("test.png", Afs01ReferralTestData.FileBytes("png"),
            patient with { PatientLastName = "FictieveAndereNaam" });
        using var response = await gp.PostAsync(UploadUrl, form);
        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
        await VerifyNothingSavedAsync(expectedReferrals: 3);
    }

    [TestMethod]
    [DataRow(6, 1)]
    [DataRow(1, 11)]
    [DataRow(3, 9)]
    public async Task LimitsRejectWithoutSaving(int count, int megabytes)
    {
        await using var api = await ReferralTestApi.StartAsync(attachmentPath: _directory);
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var form = new MultipartFormDataContent();
        form.Add(JsonContent.Create(Afs01ReferralTestData.Valid()), "referral");
        var data = new byte[megabytes * 1024 * 1024];
        "%PDF-"u8.CopyTo(data);
        "%%EOF"u8.CopyTo(data.AsSpan(data.Length - 5));
        for (var index = 0; index < count; index++)
            form.Add(new ByteArrayContent(data), "attachments", $"test-{index}.pdf");
        using var response = await gp.PostAsync(UploadUrl, form);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        await VerifyNothingSavedAsync(expectedReferrals: 2);
    }

    private async Task VerifyNothingSavedAsync(int expectedReferrals)
    {
        Assert.AreEqual(expectedReferrals, await DbContext.Referrals.CountAsync());
        Assert.IsFalse(await DbContext.Attachments.AnyAsync());
        Assert.IsFalse(Directory.Exists(_directory) && Directory.EnumerateFiles(_directory, "*",
            SearchOption.AllDirectories).Any());
    }
}
