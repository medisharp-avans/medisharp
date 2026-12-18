using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Server.Models;
using Server.Models.Claims;
using Server.Models.DTO.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Repositories.InterFaces;
using Server.Repositories.InterFaces.Claims;
using Server.Services;
using Server.Services.Claims;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Unit.Claims
{
    /// <summary>
    /// Sending the submitted claim lines to the insurer and storing its answers (DEC-01).
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimProcessingServiceTests : TestBase
    {
        private Mock<IClaimRepository> _repositoryMock = null!;
        private Mock<IInsurerClient> _insurerMock = null!;
        private Mock<IEncryptionService> _encryptionServiceMock = null!;
        private ClaimProcessingService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IClaimRepository>();
            _insurerMock = new Mock<IInsurerClient>();
            _encryptionServiceMock = new Mock<IEncryptionService>();
            _sut = new ClaimProcessingService(_repositoryMock.Object, _insurerMock.Object, TimeProvider.System,
                NullLogger<ClaimProcessingService>.Instance,
                _encryptionServiceMock.Object);

            _encryptionServiceMock
                .Setup(e => e.Decrypt(It.IsAny<string>(), It.IsAny<string>()))
                .Returns((string cipherText, string _) =>
                    cipherText.StartsWith("ENC:") ? cipherText["ENC:".Length..] : cipherText);
        }

        #region Helpers

        /// <summary>A submitted claim with one pending line per amount, each with its own treatment code.</summary>
        private static Claim SubmittedClaim(string policyNumber, params decimal[] amounts)
        {
            var encryptedPolicy = $"ENC:{policyNumber}";
            var claim = new Claim
            {
                Id = 1,
                EncryptedPolicyNumber = encryptedPolicy,
                Status = ClaimStatus.Submitted
            };
            var number = 0;
            foreach (var amount in amounts)
            {
                number++;
                claim.ClaimLines.Add(new ClaimLine
                {
                    Id = number,
                    Claim = claim,
                    SubmittedAmount = amount,
                    Status = ClaimLineStatus.Pending,
                    SubmittedAt = new DateTime(2026, 12, 8, 10, 0, 0),
                    SubmissionCount = 1,
                    Appointment = new Appointment { Referral = new Referral { TreatmentCode = $"CODE{number}" } }
                });
            }
            return claim;
        }

        private void AwaitingLines(params ClaimLine[] lines) =>
            _repositoryMock.Setup(r => r.GetLinesAwaitingInsurerAsync()).ReturnsAsync([.. lines]);

        private void InsurerAnswers(decimal reimbursed, RejectionReason? reason) =>
            _insurerMock.Setup(i => i.SubmitAsync(It.IsAny<InsurerClaimRequestDTO>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((InsurerClaimRequestDTO r, CancellationToken _) =>
                    new InsurerClaimResponseDTO(r.PolicyNumber, r.TreatmentCode, r.Amount, reimbursed, reason));

        private void InsurerFails(HttpStatusCode? status) =>
            _insurerMock.Setup(i => i.SubmitAsync(It.IsAny<InsurerClaimRequestDTO>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InsurerException("failed", status));

        #endregion

        [TestMethod]
        public async Task Process_SendsPolicyNumberTreatmentCodeAndAmount()
        {
            var claim = SubmittedClaim("ABC123456", 100m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerAnswers(100m, null);

            await _sut.ProcessAwaitingLinesAsync();

            _insurerMock.Verify(i => i.SubmitAsync(new InsurerClaimRequestDTO("ABC123456", "CODE1", 100m), It.IsAny<CancellationToken>()), Times.Once);
        }

        [TestMethod]
        public async Task Process_FullyReimbursed_StoresAmountAndProcessesTheClaim()
        {
            var claim = SubmittedClaim("ABC123456", 100m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerAnswers(100m, null);

            var answered = await _sut.ProcessAwaitingLinesAsync();

            var line = claim.ClaimLines.Single();
            Assert.AreEqual(1, answered);
            Assert.AreEqual(ClaimLineStatus.Reimbursed, line.Status);
            Assert.AreEqual(100m, line.ReimbursedAmount);
            Assert.IsNull(line.RejectionReason);
            Assert.AreEqual(ClaimStatus.Processed, claim.Status);
        }

        [TestMethod]
        public async Task Process_PartlyReimbursed_StoresAmountAndReason()
        {
            var claim = SubmittedClaim("ABC123456", 75m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerAnswers(50m, RejectionReason.PolicyCondition);

            await _sut.ProcessAwaitingLinesAsync();

            var line = claim.ClaimLines.Single();
            Assert.AreEqual(ClaimLineStatus.PartiallyReimbursed, line.Status);
            Assert.AreEqual(50m, line.ReimbursedAmount);
            Assert.AreEqual(RejectionReason.PolicyCondition, line.RejectionReason);
        }

        [TestMethod]
        public async Task Process_NothingReimbursed_RejectsTheLine()
        {
            var claim = SubmittedClaim("ABC123456", 75m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerAnswers(0m, RejectionReason.MaximumReached);

            await _sut.ProcessAwaitingLinesAsync();

            var line = claim.ClaimLines.Single();
            Assert.AreEqual(ClaimLineStatus.Rejected, line.Status);
            Assert.AreEqual(0m, line.ReimbursedAmount);
            Assert.AreEqual(RejectionReason.MaximumReached, line.RejectionReason);
        }

        [TestMethod]
        public async Task Process_UnknownPolicyNumber_RejectsTheLine()
        {
            var claim = SubmittedClaim("ONBEKEND", 75m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerFails(HttpStatusCode.NotFound);

            await _sut.ProcessAwaitingLinesAsync();

            var line = claim.ClaimLines.Single();
            Assert.AreEqual(ClaimLineStatus.Rejected, line.Status);
            Assert.AreEqual(RejectionReason.InvalidPolicyNumber, line.RejectionReason);
            Assert.AreEqual(ClaimStatus.Processed, claim.Status);
        }

        [TestMethod]
        public async Task Process_InvalidInput_RejectsTheLineSoItIsNotSentForever()
        {
            var claim = SubmittedClaim("ABC123456", 75m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerFails(HttpStatusCode.BadRequest);

            await _sut.ProcessAwaitingLinesAsync();

            Assert.AreEqual(ClaimLineStatus.Rejected, claim.ClaimLines.Single().Status);
            Assert.AreEqual(RejectionReason.InvalidRequest, claim.ClaimLines.Single().RejectionReason);
        }

        [TestMethod]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(null)]
        public async Task Process_InsurerDownOrServerError_KeepsTheLinePendingAndSavesNothing(HttpStatusCode? status)
        {
            var claim = SubmittedClaim("ABC123456", 75m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerFails(status);

            var answered = await _sut.ProcessAwaitingLinesAsync();

            Assert.AreEqual(0, answered);
            Assert.AreEqual(ClaimLineStatus.Pending, claim.ClaimLines.Single().Status);
            Assert.IsNull(claim.ClaimLines.Single().ReimbursedAmount);
            Assert.AreEqual(ClaimStatus.Submitted, claim.Status);
            _repositoryMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        }

        [TestMethod]
        public async Task Process_ClaimWithAnUnansweredLine_IsNotProcessedYet()
        {
            var claim = SubmittedClaim("ABC123456", 100m, 60m);
            AwaitingLines(claim.ClaimLines.First());
            InsurerAnswers(100m, null);

            await _sut.ProcessAwaitingLinesAsync();

            Assert.AreEqual(ClaimLineStatus.Reimbursed, claim.ClaimLines.First().Status);
            Assert.AreEqual(ClaimLineStatus.Pending, claim.ClaimLines.Last().Status);
            Assert.AreEqual(ClaimStatus.Submitted, claim.Status);
        }

        [TestMethod]
        public async Task Process_SavesAfterEveryAnsweredLine()
        {
            var claim = SubmittedClaim("ABC123456", 100m, 60m, 30m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerAnswers(30m, RejectionReason.PolicyCondition);

            var answered = await _sut.ProcessAwaitingLinesAsync();

            Assert.AreEqual(3, answered);
            _repositoryMock.Verify(r => r.SaveChangesAsync(), Times.Exactly(3));
            Assert.AreEqual(ClaimStatus.Processed, claim.Status);
        }

        [TestMethod]
        public async Task Process_AnswerAboveTheSubmittedAmount_StoresAtMostTheSubmittedAmount()
        {
            var claim = SubmittedClaim("ABC123456", 75m);
            AwaitingLines([.. claim.ClaimLines]);
            InsurerAnswers(90m, null);

            await _sut.ProcessAwaitingLinesAsync();

            Assert.AreEqual(75m, claim.ClaimLines.Single().ReimbursedAmount);
            Assert.AreEqual(ClaimLineStatus.Reimbursed, claim.ClaimLines.Single().Status);
        }
    }
}
