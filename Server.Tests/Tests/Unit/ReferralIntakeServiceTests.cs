using Microsoft.Extensions.Configuration;
using Moq;
using Server.Models;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Unit;

[TestClass]
[TestCategory("Unit")]
public class ReferralIntakeServiceTests
{
    private readonly Mock<IReferralRepository> _repository = new(MockBehavior.Strict);
    private readonly Mock<ITreatmentCodeRepository> _treatments = new(MockBehavior.Strict);
    private ReferralIntakeService Service => new(_repository.Object, _treatments.Object, new ConfigurationBuilder().Build());

    [TestMethod]
    public async Task ValidReferralUsesAuthenticatedOwnerAndNormalizedPatientDetails()
    {
        SetupTreatment();
        _repository.Setup(repo => repo.FindGeneralPractitionerIdAsync(2, CancellationToken.None)).ReturnsAsync(1);
        _repository.Setup(repo => repo.AddIntakeAsync(
                It.Is<Patient>(patient => patient.PostalCode == "1234 AB" &&
                    patient.FirstName == "Sam" && patient.NamePrefix == null && patient.PhoneNumber == null),
                It.Is<Referral>(referral => referral.GeneralPractitionerId == 1 && referral.Status == "Open" &&
                    referral.Specialism == Specialism.KNO && referral.TreatmentCode == "Z0005"),
                CancellationToken.None))
            .Returns(Task.CompletedTask);
        var request = AfsHelper.Valid() with
        {
            PatientPostalCode = "1234ab", PatientPhoneNumber = " ", PatientNamePrefix = ""
        };

        var result = await Service.CreateAsync(request, 2);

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
        var request = AfsHelper.Valid();
        request = field switch
        {
            "bsn" => request with { Bsn = null },
            "patientLastName" => request with { PatientLastName = " " },
            "specialism" => request with { Specialism = null },
            _ => request with { Urgency = (ReferralUrgency)999 },
        };

        var result = await Service.CreateAsync(request, 2);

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

        var result = await Service.CreateAsync(AfsHelper.Valid(), 2);

        Assert.IsTrue(result.MissingGeneralPractitioner);
        Assert.IsNull(result.Referral);
        _repository.VerifyAll();
    }

    private void SetupTreatment() => _treatments.Setup(repository => repository.FindByCodeAsync("Z0005",
        CancellationToken.None)).ReturnsAsync(new TreatmentCode { Code = "Z0005", Specialism = Specialism.KNO });
}
