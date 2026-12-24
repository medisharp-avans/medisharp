using Microsoft.Extensions.Configuration;
using Moq;
using Server.Models.DTO.Responses;

namespace Server.Tests.Tests.Unit.Dossier
{
    /// <summary>
    /// Unit tests voor <see cref="DossierService.GetResearchResult"/>.
    /// <see cref="IPatientRepository"/> wordt gemockt zodat er geen databaseverbinding nodig is.
    /// </summary>
    [TestClass]
    public class PatientViewServiceTests
    {
        private Mock<IPatientRepository> _repositoryMock = null!;
        private IConfiguration _configuration = null!;
        private DossierService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IPatientRepository>();
            _configuration = new ConfigurationBuilder().Build();
            _sut = new DossierService(_repositoryMock.Object, _configuration);
        }

        [TestMethod]
        public async Task GetResearchResult_ExistingPatient_ReturnsPagedResultsFromPatientMethod()
        {
            const int userId = 10;
            const int patientId = 42;
            const ResearchResultStatus status = ResearchResultStatus.Definitief;
            var query = new PagedQuery { Page = 2, PageSize = 10, Search = "Bloed" };

            var expectedResult = new PagedResult<ResearchResultOverviewResponseDTO>
            {
                Page = 2,
                PageSize = 10,
                TotalCount = 12,
                Items =
                [
                    new ResearchResultOverviewResponseDTO
                    {
                        Id = 104,
                        Status = ResearchResultStatus.Definitief,
                        Type = "Bloedonderzoek",
                        Value = "HbA1c: 42 mmol/mol",
                        Note = "Binnen referentiewaarde",
                        ReleasedAt = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc),
                        EnteredByName = "Dr. De Vries",
                        Attachments = []
                    }
                ]
            };

            _repositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync(new Patient { Id = patientId, UserId = userId });

            _repositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync((GeneralPractitioner?)null);

            _repositoryMock
                .Setup(r => r.GetResearchResultsPagedForPatientAsync(patientId, query, status))
                .ReturnsAsync(expectedResult);

            var result = await _sut.GetResearchResult(query, userId, status);

            Assert.AreEqual(2, result.Page);
            Assert.AreEqual(10, result.PageSize);
            Assert.AreEqual(12, result.TotalCount);
            Assert.AreEqual(1, result.Items.Count);
            Assert.AreEqual(104, result.Items[0].Id);
            Assert.AreEqual("Bloedonderzoek", result.Items[0].Type);
            Assert.AreEqual("Dr. De Vries", result.Items[0].EnteredByName);

            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForPatientAsync(patientId, query, status),
                Times.Once);
            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForGeneralPractitionerAsync(
                    It.IsAny<int>(),
                    It.IsAny<PagedQuery>(),
                    It.IsAny<ResearchResultStatus?>()),
                Times.Never);
        }

        [TestMethod]
        public async Task GetResearchResult_ExistingGeneralPractitioner_ReturnsPagedResultsFromGpMethod()
        {
            const int userId = 25;
            const int gpId = 8;
            const ResearchResultStatus status = ResearchResultStatus.Definitief;
            var query = new PagedQuery { Page = 1, PageSize = 10 };

            var expectedResult = new PagedResult<ResearchResultOverviewResponseDTO>
            {
                Page = 1,
                PageSize = 10,
                TotalCount = 1,
                Items =
                [
                    new ResearchResultOverviewResponseDTO
                    {
                        Id = 10,
                        Status = ResearchResultStatus.Definitief,
                        Type = "Longfunctie",
                        Value = "FEV1 92%",
                        Note = "Zie ook de notitie bij de afspraak.",
                        ReleasedAt = new DateTime(2026, 11, 5, 13, 30, 0),
                        EnteredByName = "Dr. Bos",
                        Attachments = []
                    }
                ]
            };

            _repositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync((Patient?)null);

            _repositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync(new GeneralPractitioner { Id = gpId, UserId = userId });

            _repositoryMock
                .Setup(r => r.GetResearchResultsPagedForGeneralPractitionerAsync(gpId, query, status))
                .ReturnsAsync(expectedResult);

            var result = await _sut.GetResearchResult(query, userId, status);

            Assert.AreEqual(1, result.TotalCount);
            Assert.AreEqual(1, result.Items.Count);
            Assert.AreEqual(10, result.Items[0].Id);
            Assert.AreEqual("Longfunctie", result.Items[0].Type);

            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForGeneralPractitionerAsync(gpId, query, status),
                Times.Once);
            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForPatientAsync(
                    It.IsAny<int>(),
                    It.IsAny<PagedQuery>(),
                    It.IsAny<ResearchResultStatus?>()),
                Times.Never);
        }

        [TestMethod]
        public async Task GetResearchResult_UnknownUser_ThrowsKeyNotFoundExceptionAndDoesNotQueryResults()
        {
            const int unknownUserId = 999;
            const ResearchResultStatus status = ResearchResultStatus.Concept;
            var query = new PagedQuery();

            _repositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(unknownUserId))
                .ReturnsAsync((Patient?)null);

            _repositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(unknownUserId))
                .ReturnsAsync((GeneralPractitioner?)null);

            var exception = await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.GetResearchResult(query, unknownUserId, status));

            Assert.AreEqual(
                "De gebruiker die de actie wilde uitvoeren kon niet worden gevonden.",
                exception.Message);

            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForPatientAsync(
                    It.IsAny<int>(),
                    It.IsAny<PagedQuery>(),
                    It.IsAny<ResearchResultStatus?>()),
                Times.Never);
            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForGeneralPractitionerAsync(
                    It.IsAny<int>(),
                    It.IsAny<PagedQuery>(),
                    It.IsAny<ResearchResultStatus?>()),
                Times.Never);
        }
    }
}