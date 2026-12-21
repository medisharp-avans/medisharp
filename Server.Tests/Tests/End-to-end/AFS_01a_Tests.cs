using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.PageModels.GpPages;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.EndToEnd;

[TestClass]
public class AFS_01a_Tests : EndToEndTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    [TestMethod, TestCategory("TC-AFS-01a_1_1")]
    [DataRow(ReferralUrgency.Regulier)]
    [DataRow(ReferralUrgency.Urgent)]
    public async Task GpCanCreateAReferralThatIsPlannedAutomatically(ReferralUrgency urgency)
    {
        var page = OpenForm();
        page.Fill(Afs01ReferralTestData.Valid() with { PatientPhoneNumber = null, Urgency = urgency });
        page.Submit();
        page.WaitForConfirmation();

        var referral = await FindCreatedReferralAsync();
        Assert.AreEqual(ReferralStatus.Ingepland, referral.Status);
        Assert.AreEqual(urgency, referral.Urgency);
        Assert.IsNull(referral.Patient.PhoneNumber);
        Assert.IsTrue(await DbContext.Appointments.AnyAsync(a =>
            a.ReferralId == referral.Id && a.PatientId == referral.PatientId));
    }

    [TestMethod, TestCategory("TC-AFS-01a_1_1")]
    public void HospitalStaffCanSeeAnOpenReferral()
    {
        var page = OpenReferrals(TestDbInitializer.StaffEmail);
        page.OpenQueue();
        CollectionAssert.AreEqual(new[] { "Cardiologie", "ABC123", "Jan Jansen", "111222333" },
            page.FindOpenReferral("111222333"));
    }

    [TestMethod, TestCategory("TC-AFS-01a_1_2")]
    public async Task InvalidPostalCodeShowsAValidationMessage()
    {
        var page = OpenForm();
        page.Fill(Afs01ReferralTestData.Valid() with { PatientPostalCode = "t" });
        page.Submit();

        StringAssert.Contains(page.WaitForError(), "Vul een postcode in met 4 cijfers en 2 letters");
        await AssertNoNewReferralAsync();
    }

    [TestMethod, TestCategory("TC-AFS-01a_1_3")]
    public void PatientCannotOpenTheReferralFormOrQueue()
    {
        new LoginPage(Driver).LoginAs("jan.jansen@test.nl");
        Driver.Navigate().GoToUrl(TestSettings.ClientUrl + "/verwijsbrieven/nieuw");
        Driver.WaitForUrl("/403");
        Driver.Navigate().GoToUrl(TestSettings.ClientUrl + "/verwijsbrieven/open");
        Driver.WaitForUrl("/403");
    }

    [TestMethod, TestCategory("TC-AFS-01a_3_1")]
    public async Task GpCanSeeOwnReferralsWithoutPlanningControls()
    {
        var page = OpenReferrals(TestDbInitializer.GpEmail);
        page.OpenQueue();
        CollectionAssert.AreEqual(new[] { "Cardiologie", "ABC123", "Jan Jansen", "111222333" },
            page.FindOpenReferral("111222333"));
        Assert.IsFalse(page.CanPlanAppointment());
        Assert.IsFalse(await DbContext.Appointments.AnyAsync());
    }

    [TestMethod, TestCategory("TC-AFS-01a_4_1")]
    public async Task OnlyTheSelectedMedicalInformationIsSaved()
    {
        var page = OpenForm();
        var request = Afs01ReferralTestData.Valid();
        page.Fill(request);
        page.Submit();
        page.WaitForConfirmation();

        var referral = await FindCreatedReferralAsync();
        Assert.AreEqual(request.MedicalInformation, referral.MedicalInformation);
        Assert.AreEqual(request.ReasonForReferral, referral.Reason);
        Assert.AreEqual(request.Medication, referral.Medication);
        Assert.AreEqual(request.Allergies, referral.Allergies);
        Assert.AreEqual(request.PatientPostalCode, referral.Patient.PostalCode);
    }

    [TestMethod, TestCategory("TC-AFS-01a_4_2")]
    [DataRow("pdf")]
    [DataRow("png")]
    public async Task OptionalAttachmentCanBeUploadedInTheForm(string format)
    {
        var file = Path.Combine(Path.GetTempPath(), $"medisharp-afs01a-{Guid.NewGuid():N}.{format}");
        try
        {
            await File.WriteAllBytesAsync(file, Afs01ReferralTestData.FileBytes(format));
            var page = OpenForm();
            page.Fill(Afs01ReferralTestData.Valid());
            page.Attach(file);
            page.Submit();
            page.WaitForConfirmation();

            var referral = await FindCreatedReferralAsync();
            var stored = await DbContext.Attachments.SingleAsync(attachment => attachment.ReferralId == referral.Id);
            Assert.AreEqual(Path.GetFileName(file), stored.FileName);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod, TestCategory("TC-AFS-01a_2_1"), TestCategory("TC-AFS-01a_5_1"), TestCategory("TC-AFS-01a_6_1")]
    [DataRow("referral-specialty")]
    [DataRow("patient-bsn")]
    [DataRow("referral-treatment")]
    public async Task RequiredFieldPreventsSaving(string fieldId)
    {
        var page = OpenForm();
        var request = Afs01ReferralTestData.Valid();
        request = fieldId switch
        {
            "referral-specialty" => request with { Specialism = null, TreatmentCode = null },
            "patient-bsn" => request with { Bsn = null },
            _ => request with { TreatmentCode = null }
        };
        page.Fill(request);
        page.Submit();

        Assert.IsFalse(string.IsNullOrWhiteSpace(page.ValidationMessage(fieldId)));
        await AssertNoNewReferralAsync();
    }

    [TestMethod]
    public async Task ConflictingDemographicsAreReportedInTheReferralForm()
    {
        var page = OpenForm();
        page.Fill(Afs01ReferralTestData.Valid() with { Bsn = "111222333", PatientLastName = "AndereTestnaam" });
        page.Submit();

        StringAssert.Contains(page.WaitForError(), "Dit BSN hoort al bij een patiënt met andere gegevens");
        await AssertNoNewReferralAsync();
    }

    private ReferralPage OpenForm()
    {
        var page = OpenReferrals(TestDbInitializer.GpEmail);
        page.OpenForm();
        return page;
    }

    private ReferralPage OpenReferrals(string email)
    {
        new LoginPage(Driver).LoginAs(email);
        new PortalNavigation(Driver).GoToReferrals();
        return new ReferralPage(Driver);
    }

    private Task<Referral> FindCreatedReferralAsync() =>
        DbContext.Referrals.AsNoTracking().Include(referral => referral.Patient)
            .SingleAsync(referral => referral.Patient.Bsn == Afs01ReferralTestData.Bsn);

    private async Task AssertNoNewReferralAsync() =>
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
}
