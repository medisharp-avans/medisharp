
using Moq;
using Server.Exceptions;
using Server.Models.Claims_and_invoices;
using Server.Models.DTO;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Models.Enums.Claims_and_invoices;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Services.InterFaces;

namespace Server.Tests.Tests.Unit
{
    /// <summary>
    /// Covers the paging numbers of the claims overview (DEC-01) and the rules for putting a fulfilled
    /// appointment on a claim. The search and sort themselves, and the database guarantees, are tested
    /// against the database in ClaimRepositoryTests and ClaimRepositoryAddLineTests.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimServiceTests : TestBase
    {
        private const int AppointmentId = 7;
        private const int PatientId = 3;

        private Mock<IClaimRepository> _repositoryMock = null!;
        private Mock<IEncryptionService> _encryptionServiceMock = null!;
        private ClaimService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IClaimRepository>();
            _encryptionServiceMock = new Mock<IEncryptionService>();

            _encryptionServiceMock
                .Setup(e => e.Decrypt(It.IsAny<string>(), "PatientPolicyNumbers"))
                .Returns((string value, string purpose) => value);

            _sut = new ClaimService(_repositoryMock.Object, _encryptionServiceMock.Object);
        }

        private static ClaimableAppointment Claimable(
            AppointmentStatus status = AppointmentStatus.Voltooid,
            bool hasInsurance = true,
            string? encryptedPolicyNumber = "POLIS-TEST",
            decimal? amount = 80m) =>
            new(AppointmentId, PatientId, hasInsurance, encryptedPolicyNumber, status, amount);

        private void SetupAppointment(ClaimableAppointment? appointment) =>
            _repositoryMock.Setup(r => r.GetClaimableAppointmentAsync(AppointmentId)).ReturnsAsync(appointment);

        private void VerifyNothingWasClaimed() =>
            _repositoryMock.Verify(r => r.AddLineToOpenClaimAsync(
                It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>()), Times.Never);

        [TestMethod]
        public async Task GetOverviewPageAsync_ReturnsPagingNumbers()
        {
            var query = new PagedQuery { Page = 2, PageSize = 10 };
            List<ClaimOverviewDTO> items = [new() { Id = 11 }, new() { Id = 12 }];
            _repositoryMock.Setup(r => r.GetOverviewPageAsync(query, null)).ReturnsAsync((items, 12));

            var result = await _sut.GetOverviewPageAsync(query);

            Assert.AreEqual(2, result.Items.Count);
            Assert.AreEqual(11, result.Items[0].Id);
            Assert.AreEqual(12, result.Items[1].Id);
            Assert.AreEqual(2, result.Page);
            Assert.AreEqual(10, result.PageSize);
            Assert.AreEqual(12, result.TotalCount);
            Assert.AreEqual(2, result.TotalPages);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_NoClaims_ReturnsZeroPages()
        {
            var query = new PagedQuery();
            List<ClaimOverviewDTO> noItems = [];
            _repositoryMock.Setup(r => r.GetOverviewPageAsync(query, null)).ReturnsAsync((noItems, 0));

            var result = await _sut.GetOverviewPageAsync(query);

            Assert.IsEmpty(result.Items);
            Assert.AreEqual(0, result.TotalPages);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_PassesTheStatusFilterToTheRepository()
        {
            var query = new PagedQuery();
            List<ClaimOverviewDTO> items = [new() { Id = 1, Status = ClaimStatus.ReadyToSend }];
            _repositoryMock.Setup(r => r.GetOverviewPageAsync(query, ClaimStatus.ReadyToSend)).ReturnsAsync((items, 1));

            var result = await _sut.GetOverviewPageAsync(query, ClaimStatus.ReadyToSend);

            Assert.AreEqual(1, result.Items.Count);
            Assert.AreEqual(1, result.Items[0].Id);
            Assert.AreEqual(ClaimStatus.ReadyToSend, result.Items[0].Status);
            _repositoryMock.Verify(r => r.GetOverviewPageAsync(query, ClaimStatus.ReadyToSend), Times.Once);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_DecryptsPolicyNumber()
        {
            var query = new PagedQuery();
            List<ClaimOverviewDTO> items =
            [
                new() { Id = 1, PolicyNumber = "ENCRYPTED-POLIS" }
            ];

            _repositoryMock
                .Setup(r => r.GetOverviewPageAsync(query, null))
                .ReturnsAsync((items, 1));

            _encryptionServiceMock
                .Setup(e => e.Decrypt("ENCRYPTED-POLIS", "ClaimPolicyNumbers"))
                .Returns("POLIS-123");

            var result = await _sut.GetOverviewPageAsync(query);

            Assert.AreEqual("POLIS-123", result.Items[0].PolicyNumber);

            _encryptionServiceMock.Verify(
                e => e.Decrypt("ENCRYPTED-POLIS", "ClaimPolicyNumbers"),
                Times.Once);
        }

        [TestMethod]
        public async Task CountToReviewAsync_ReturnsRepositoryResult()
        {
            _repositoryMock.Setup(r => r.CountToReviewAsync()).ReturnsAsync(3);

            Assert.AreEqual(3, await _sut.CountToReviewAsync());
        }

        [TestMethod]
        public async Task AddClaimLineAsync_FulfilledAppointment_UsesPatientPolicyAndAmountFromTheAppointment()
        {
            var claim = new Claim { Id = 5 };
            SetupAppointment(Claimable(encryptedPolicyNumber: "POLIS-XYZ", amount: 125.50m));
            _repositoryMock
                .Setup(r => r.AddLineToOpenClaimAsync(PatientId, "POLIS-XYZ", AppointmentId, 125.50m))
                .ReturnsAsync(claim);

            var result = await _sut.AddClaimLineAsync(AppointmentId);

            Assert.AreSame(claim, result);
            _repositoryMock.Verify(r => r.AddLineToOpenClaimAsync(PatientId, "POLIS-XYZ", AppointmentId, 125.50m), Times.Once);
        }

        [TestMethod]
        public async Task AddClaimLineAsync_UnknownAppointment_ThrowsKeyNotFound()
        {
            SetupAppointment(null);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => _sut.AddClaimLineAsync(AppointmentId));

            VerifyNothingWasClaimed();
        }

        [TestMethod]
        [DataRow(AppointmentStatus.Ingepland)]
        [DataRow(AppointmentStatus.Geannuleerd)]
        public async Task AddClaimLineAsync_AppointmentNotFulfilled_ThrowsInvalidOperation(AppointmentStatus status)
        {
            SetupAppointment(Claimable(status: status));

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.AddClaimLineAsync(AppointmentId));

            VerifyNothingWasClaimed();
        }

        [TestMethod]
        public async Task AddClaimLineAsync_PatientWithoutInsurance_ThrowsInvalidOperation()
        {
            SetupAppointment(Claimable(hasInsurance: false));

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.AddClaimLineAsync(AppointmentId));

            VerifyNothingWasClaimed();
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("   ")]
        public async Task AddClaimLineAsync_MissingPolicyNumber_ThrowsInvalidOperation(string? policyNumber)
        {
            SetupAppointment(Claimable(encryptedPolicyNumber: policyNumber));

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.AddClaimLineAsync(AppointmentId));

            VerifyNothingWasClaimed();
        }

        [TestMethod]
        public async Task AddClaimLineAsync_NoReferralWithTreatment_ThrowsInvalidOperation()
        {
            SetupAppointment(Claimable(amount: null));

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.AddClaimLineAsync(AppointmentId));

            VerifyNothingWasClaimed();
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(-5)]
        public async Task AddClaimLineAsync_NoPositiveCost_ThrowsInvalidOperation(int amount)
        {
            SetupAppointment(Claimable(amount: amount));

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.AddClaimLineAsync(AppointmentId));

            VerifyNothingWasClaimed();
        }

        [TestMethod]
        public async Task AddClaimLineAsync_AppointmentAlreadyClaimed_PassesTheExceptionOn()
        {
            SetupAppointment(Claimable());
            _repositoryMock
                .Setup(r => r.AddLineToOpenClaimAsync(PatientId, "POLIS-TEST", AppointmentId, 80m))
                .ThrowsAsync(new AppointmentAlreadyClaimedException(AppointmentId));

            await Assert.ThrowsExactlyAsync<AppointmentAlreadyClaimedException>(() => _sut.AddClaimLineAsync(AppointmentId));
        }

        [TestMethod]
        public async Task AddClaimLineAsync_RepositoryFails_ThrowsException()
        {
            SetupAppointment(Claimable());

            _repositoryMock
                .Setup(r => r.AddLineToOpenClaimAsync(
                    PatientId,
                    "POLIS-TEST",
                    AppointmentId,
                    80m))
                .ThrowsAsync(new InvalidOperationException("Databasefout"));

            var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => _sut.AddClaimLineAsync(AppointmentId));

            Assert.AreEqual("Databasefout", exception.Message);
        }
    }
}
