using Microsoft.Extensions.Configuration;
using Moq;
using Server.Extensions;
using Server.Repositories.Interfaces;
using Server.Services;
using Server.Services.Interfaces;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Unit.GeneralPractitionerPortal;

[TestClass]
[TestCategory("Unit")]
public class ReferralIntakeServiceTests
{
    private readonly Mock<IReferralRepository> _repository = new(MockBehavior.Strict);
    private readonly Mock<ITreatmentCodeRepository> _treatments = new(MockBehavior.Strict);
    private readonly Mock<IAppointmentService> _appointments = new();
    private ReferralIntakeService CreateService(bool autoSchedulingEnabled = true) =>
        new(_repository.Object, _treatments.Object, _appointments.Object, Mock.Of<IPlanningRepository>(), new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{FeatureFlags.SectionName}:{Feature.AppointmentAutoScheduling}"] = autoSchedulingEnabled.ToString()
            }).Build());

    [TestMethod]
    public async Task ValidReferralUsesAuthenticatedOwnerAndNormalizedPatientDetails()
    {
        SetupTreatment();
        _repository.Setup(repo => repo.IsEmailOfOtherPatientAsync(It.IsAny<string>(), It.IsAny<string>(), CancellationToken.None))
            .ReturnsAsync(false);
        _repository.Setup(repo => repo.FindGeneralPractitionerIdAsync(2, CancellationToken.None)).ReturnsAsync(1);
        _repository.Setup(repo => repo.AddIntakeAsync(
                It.Is<Patient>(patient => patient.PostalCode == "1234AB" &&
                    patient.FirstName == "Sam" && patient.NamePrefix == null && patient.PhoneNumber == null),
                It.Is<Referral>(referral => referral.GeneralPractitionerId == 1 && referral.Status == ReferralStatus.Open &&
                    referral.Specialism == Specialism.KNO && referral.TreatmentCode == "Z0005"),
                CancellationToken.None))
            .Returns(Task.CompletedTask);
        var request = Afs01ReferralTestData.Valid() with
        {
            PatientPostalCode = "1234ab", PatientPhoneNumber = " ", PatientNamePrefix = ""
        };

        var result = await CreateService().CreateAsync(request, 2);

        Assert.IsNotNull(result.Referral);
        Assert.AreEqual(0, result.Errors.Count);
        _repository.VerifyAll();
    }

    [TestMethod]
    [DataRow("bsn")]
    [DataRow("patientLastName")]
    [DataRow("specialism")]
    [DataRow("urgency")]
    public async Task InvalidInputDoesNotReachTheRepositories(string field)
    {
        var request = Afs01ReferralTestData.Valid();
        request = field switch
        {
            "bsn" => request with { Bsn = null },
            "patientLastName" => request with { PatientLastName = " " },
            "specialism" => request with { Specialism = null },
            _ => request with { Urgency = (ReferralUrgency)999 },
        };

        var result = await CreateService().CreateAsync(request, 2);

        Assert.IsNull(result.Referral);
        Assert.IsTrue(result.Errors.ContainsKey(field));
        _repository.VerifyNoOtherCalls();
        _treatments.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task AUserWithoutAGpProfileCannotSaveAReferral()
    {
        SetupTreatment();
        _repository.Setup(repo => repo.FindGeneralPractitionerIdAsync(2, CancellationToken.None))
            .ReturnsAsync((int?)null);

        var result = await CreateService().CreateAsync(Afs01ReferralTestData.Valid(), 2);

        Assert.IsTrue(result.MissingGeneralPractitioner);
        Assert.IsNull(result.Referral);
        _repository.VerifyAll();
    }

    [TestMethod]
    public async Task SavedReferralIsPlannedAndOnlyItsStatusIsReturned()
    {
        SetupValidSave();
        var start = new DateTime(2027, 1, 12, 9, 0, 0);
        _appointments.Setup(service => service.ScheduleReferralAsync(It.IsAny<Referral>(), CancellationToken.None))
            .Callback<Referral, CancellationToken>((referral, _) => referral.Status = ReferralStatus.Ingepland)
            .ReturnsAsync(new Appointment { StartTime = start, EndTime = start.AddHours(1) });

        var result = await CreateService().CreateAsync(Afs01ReferralTestData.Valid(), 2);

        Assert.AreEqual("Ingepland", result.Referral!.Status);
        _appointments.Verify(service => service.ScheduleReferralAsync(
            It.Is<Referral>(referral => referral.TreatmentCode == "Z0005"), CancellationToken.None), Times.Once);
    }

    [TestMethod]
    public async Task ReferralStaysOpenWhenNoSlotIsFree()
    {
        SetupValidSave();
        _appointments.Setup(service => service.ScheduleReferralAsync(It.IsAny<Referral>(), CancellationToken.None))
            .ReturnsAsync((Appointment?)null);

        var result = await CreateService().CreateAsync(Afs01ReferralTestData.Valid(), 2);

        Assert.AreEqual("Open", result.Referral!.Status);
    }

    [TestMethod]
    public async Task ReferralIsSavedWithoutPlanningWhenAutoSchedulingIsDisabled()
    {
        SetupValidSave();

        var result = await CreateService(autoSchedulingEnabled: false).CreateAsync(Afs01ReferralTestData.Valid(), 2);

        Assert.AreEqual("Open", result.Referral!.Status);
        _repository.VerifyAll();
        _appointments.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task InvalidInputIsNotPlanned()
    {
        var result = await CreateService().CreateAsync(Afs01ReferralTestData.Valid() with { Bsn = null }, 2);

        Assert.IsNull(result.Referral);
        _appointments.VerifyNoOtherCalls();
    }

    private void SetupValidSave()
    {
        SetupTreatment();
        _repository.Setup(repo => repo.IsEmailOfOtherPatientAsync(It.IsAny<string>(), It.IsAny<string>(), CancellationToken.None))
            .ReturnsAsync(false);
        _repository.Setup(repo => repo.FindGeneralPractitionerIdAsync(2, CancellationToken.None)).ReturnsAsync(1);
        _repository.Setup(repo => repo.AddIntakeAsync(It.IsAny<Patient>(), It.IsAny<Referral>(), CancellationToken.None))
            .Returns(Task.CompletedTask);
    }

    private void SetupTreatment() => _treatments.Setup(repository => repository.FindByCodeAsync("Z0005",
        CancellationToken.None)).ReturnsAsync(new TreatmentCode { Code = "Z0005", Specialism = Specialism.KNO });
}
