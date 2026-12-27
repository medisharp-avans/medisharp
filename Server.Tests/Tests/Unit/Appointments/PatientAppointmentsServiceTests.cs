using Moq;
using Server.Repositories.Interfaces;
using Server.Services;
using Server.Services.Interfaces;
using Server.Services.Interfaces.Claims;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Unit.Appointments
{
    /// <summary>Unit tests voor PAT-02b: een patiënt ziet al zijn afspraken, met locatie.</summary>
    [TestClass]
    public class PatientAppointmentsServiceTests : TestBase
    {
        private static readonly DateTime Now = new(2027, 1, 11, 12, 0, 0);
        private const string Location = "Teststraat 1, 1234 AB Teststad";
        private const int UserId = 10;
        private const int PatientId = 1;

        private Mock<IAppointmentRepository> _repository = null!;
        private AppointmentService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repository = new Mock<IAppointmentRepository>();
            _repository.Setup(r => r.GetPatientIdByUserIdAsync(UserId)).ReturnsAsync(PatientId);
            _repository
                .Setup(r => r.GetOverviewAsync(It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>()))
                .ReturnsAsync([new AppointmentOverviewItemDTO { Id = 1, StartTime = Now, EndTime = Now.AddHours(1), Status = "Voltooid" }]);

            _sut = new AppointmentService(_repository.Object, Mock.Of<IPlanningService>(), Mock.Of<IPlanningRepository>(),
                Mock.Of<ICalculateService>(), Mock.Of<IClaimService>(), Mock.Of<IAppointmentNotificationService>(),
                FixedTimeProvider.AtDutchTime(Now),
                Microsoft.Extensions.Options.Options.Create(new AppointmentNotificationOptions { Location = Location }));
        }

        [TestMethod, TestCategory("TC-PAT-02b_2_1")]
        public async Task GetAppointments_AsPatientWithoutPeriod_HasNoDateLimit()
        {
            await _sut.GetAppointmentsAsync(UserId, UserRole.Patient, null, null);

            _repository.Verify(r => r.GetOverviewAsync(PatientId, null, null, null), Times.Once);
        }

        [TestMethod]
        public async Task GetAppointments_AsEmployeeWithoutPeriod_KeepsDefaultPeriod()
        {
            await _sut.GetAppointmentsAsync(40, UserRole.Ziekenhuismedewerker, null, null);

            _repository.Verify(r => r.GetOverviewAsync(null, null,
                It.Is<DateTime?>(d => d != null), It.Is<DateTime?>(d => d != null)), Times.Once);
        }

        [TestMethod]
        public async Task GetAppointments_AsPatientWithPeriodOverOneYear_IsRejected()
        {
            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                _sut.GetAppointmentsAsync(UserId, UserRole.Patient, Now, Now.AddDays(400)));
        }

        [TestMethod, TestCategory("TC-PAT-02b_1_1")]
        public async Task GetAppointments_ReturnsLocation()
        {
            var items = await _sut.GetAppointmentsAsync(UserId, UserRole.Patient, null, null);

            Assert.AreEqual(Location, items.Single().Location);
        }
    }
}
