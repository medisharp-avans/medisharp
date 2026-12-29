using Moq;
using Server.Repositories.Interfaces;
using Server.Services;
using Server.Services.Interfaces;

namespace Server.Tests.Tests.Unit.PatientPortal
{
    /// <summary>Unit tests voor PAT-02a: de patiënt bekijkt zijn eigen voorschrijvingen.</summary>
    [TestClass]
    public class PrescriptionServiceTests
    {
        private Mock<IPrescriptionRepository> _repositoryMock = null!;
        private Mock<IAuditService> _auditServiceMock = null!;
        private PrescriptionService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IPrescriptionRepository>();
            _auditServiceMock = new Mock<IAuditService>();
            _sut = new PrescriptionService(_repositoryMock.Object, _auditServiceMock.Object);
        }

        // AC-PAT-02a_1 – Nieuwste bovenaan
        [TestMethod]
        public async Task GetOwn_PrescriptionsOfThePatient_ReturnedInTheSameOrder()
        {
            var query = new PagedQuery();
            var page = new PagedResult<PrescriptionDTO>
            {
                Items =
                [
                    new() { Id = 2, Medication = "Omeprazol", StartDate = new DateOnly(2025, 6, 10) },
                    new() { Id = 1, Medication = "Paracetamol", StartDate = new DateOnly(2012, 3, 1) }
                ],
                Page = 1,
                PageSize = 20,
                TotalCount = 2
            };
            _repositoryMock.Setup(r => r.GetPageForPatientUserAsync(7, query, null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(page);

            var result = await _sut.GetOwnAsync(7, query, null, CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "Omeprazol", "Paracetamol" }, result.Items.Select(p => p.Medication).ToArray());
            Assert.AreEqual(2, result.TotalCount);
        }

        [TestMethod]
        public async Task GetOwn_LogsThatThePrescriptionsWereViewed()
        {
            _repositoryMock.Setup(r => r.GetPageForPatientUserAsync(7, It.IsAny<PagedQuery>(), It.IsAny<PrescriptionStatus?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PagedResult<PrescriptionDTO>());

            await _sut.GetOwnAsync(7, new PagedQuery(), null, CancellationToken.None);

            _auditServiceMock.Verify(a => a.LogViewAsync(
                nameof(Prescription), null, It.IsAny<int?>(), It.IsAny<string?>()), Times.Once);
        }
    }
}
