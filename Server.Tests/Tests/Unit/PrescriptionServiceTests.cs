using Moq;
using Server.Models;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Services.InterFaces;

namespace Server.Tests.Tests.Unit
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
            IReadOnlyList<PrescriptionDTO> prescriptions =
            [
                new() { Id = 2, Medication = "Omeprazol", PrescribedAt = new DateTime(2025, 6, 10) },
                new() { Id = 1, Medication = "Paracetamol", PrescribedAt = new DateTime(2012, 3, 1) }
            ];
            _repositoryMock.Setup(r => r.GetForPatientUserAsync(7, It.IsAny<CancellationToken>()))
                .ReturnsAsync(prescriptions);

            var result = await _sut.GetOwnAsync(7, CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "Omeprazol", "Paracetamol" }, result.Select(p => p.Medication).ToArray());
        }

        [TestMethod]
        public async Task GetOwn_LogsThatThePrescriptionsWereViewed()
        {
            _repositoryMock.Setup(r => r.GetForPatientUserAsync(7, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            await _sut.GetOwnAsync(7, CancellationToken.None);

            _auditServiceMock.Verify(a => a.LogViewAsync(
                nameof(Prescription), null, It.IsAny<int?>(), It.IsAny<string?>()), Times.Once);
        }
    }
}
