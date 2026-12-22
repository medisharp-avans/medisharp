using Microsoft.Extensions.Configuration;
using Moq;
using Server.Models.DTO.Responses;

namespace Server.Tests.Tests.Unit.Dossier
{
    /// <summary>
    /// Unit tests voor <see cref="DossierService.GetResearchResultPatient"/>.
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
        public async Task GetResearchResultPatient_ExistingPatient_ReturnsPagedResultsFromRepository()
        {
            const int userId = 10;
            const int patientId = 42;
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
                .Setup(r => r.GetResearchResultsPagedAsync(patientId, query))
                .ReturnsAsync(expectedResult);

            var result = await _sut.GetResearchResultPatient(query, userId);

            Assert.AreEqual(2, result.Page);
            Assert.AreEqual(10, result.PageSize);
            Assert.AreEqual(12, result.TotalCount);
            Assert.AreEqual(1, result.Items.Count);
            Assert.AreEqual(104, result.Items[0].Id);
            Assert.AreEqual("Bloedonderzoek", result.Items[0].Type);
            Assert.AreEqual("Dr. De Vries", result.Items[0].EnteredByName);
        }

        [TestMethod]
        public async Task GetResearchResultPatient_ExistingPatient_CallsRepositoryWithResolvedPatientIdAndQuery()
        {
            const int userId = 7;
            const int patientId = 88;
            var query = new PagedQuery { Page = 1, PageSize = 10, SortBy = "releasedat", SortDescending = false };

            _repositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync(new Patient { Id = patientId, UserId = userId });

            _repositoryMock
                .Setup(r => r.GetResearchResultsPagedAsync(patientId, query))
                .ReturnsAsync(new PagedResult<ResearchResultOverviewResponseDTO>());

            await _sut.GetResearchResultPatient(query, userId);

            _repositoryMock.Verify(r => r.GetPatientByUserIdAsync(userId), Times.Once);
            _repositoryMock.Verify(r => r.GetResearchResultsPagedAsync(patientId, query), Times.Once);
        }

        [TestMethod]
        public async Task GetResearchResultPatient_UnknownUser_ThrowsKeyNotFoundExceptionAndDoesNotQueryResults()
        {
            const int unknownUserId = 999;
            var query = new PagedQuery();

            _repositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(unknownUserId))
                .ReturnsAsync((Patient?)null);

            var exception = await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.GetResearchResultPatient(query, unknownUserId));

            StringAssert.Contains(exception.Message, unknownUserId.ToString());
            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedAsync(It.IsAny<int>(), It.IsAny<PagedQuery>()),
                Times.Never);
        }
    }
}