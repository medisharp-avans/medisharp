using Moq;
using Microsoft.Extensions.Configuration;
using Server.Repositories.Interfaces.Claims;
using Server.Services.Claims;

namespace Server.Tests.Tests.Unit.Claims
{
    /// <summary>
    /// The rules that decide whether a processed claim may be corrected and sent again or must be handled
    /// by hand, and how ClaimService applies them. The reason text and the flags in the details are checked too.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-02")]
    public class ClaimResubmissionTests : TestBase
    {
        private const int ClaimId = 5;
        private const string ClaimPurpose = "ClaimPolicyNumbers";

        private Mock<IClaimRepository> _repositoryMock = null!;
        private Mock<IEncryptionService> _encryptionServiceMock = null!;
        private ClaimService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IClaimRepository>();
            _encryptionServiceMock = new Mock<IEncryptionService>();
            _encryptionServiceMock.Setup(e => e.Decrypt(It.IsAny<string>(), ClaimPurpose)).Returns((string v, string _) => v);
            _encryptionServiceMock.Setup(e => e.Encrypt(It.IsAny<string>(), ClaimPurpose)).Returns((string v, string _) => "enc:" + v);
            _sut = new ClaimService(_repositoryMock.Object, _encryptionServiceMock.Object, new ConfigurationManager());
        }

        private static ClaimLine Line(
            ClaimLineStatus status,
            RejectionReason? reason = null,
            int submissionCount = 1,
            decimal? reimbursed = 0m) =>
            new()
            {
                Id = 1,
                SubmittedAmount = 100m,
                Status = status,
                RejectionReason = reason,
                ReimbursedAmount = reimbursed,
                SubmissionCount = submissionCount,
                SubmittedAt = DateTime.UtcNow.AddDays(-1)
            };

        private Claim ClaimWith(ClaimStatus status, params ClaimLine[] lines)
        {
            var claim = new Claim { Id = ClaimId, Status = status, EncryptedPolicyNumber = "POL-WRONG" };
            foreach (var line in lines) claim.ClaimLines.Add(line);
            _repositoryMock.Setup(r => r.GetForResubmissionAsync(ClaimId)).ReturnsAsync(claim);
            return claim;
        }

        // Only a policy number problem that was not sent again before can be corrected.
        [TestMethod]
        [DataRow(ClaimLineStatus.Rejected, RejectionReason.InvalidPolicyNumber, 1, true)]
        [DataRow(ClaimLineStatus.PartiallyReimbursed, RejectionReason.InvalidPolicyNumber, 1, true)]
        [DataRow(ClaimLineStatus.Rejected, RejectionReason.MaximumReached, 1, false)]
        [DataRow(ClaimLineStatus.Rejected, RejectionReason.PolicyCondition, 1, false)]
        [DataRow(ClaimLineStatus.Rejected, RejectionReason.InvalidRequest, 1, false)]
        [DataRow(ClaimLineStatus.Rejected, RejectionReason.InvalidPolicyNumber, 2, false)]
        [DataRow(ClaimLineStatus.Reimbursed, null, 1, false)]
        [DataRow(ClaimLineStatus.Pending, null, 1, false)]
        public void IsCorrectable_FollowsTheRules(ClaimLineStatus status, RejectionReason? reason, int submissions, bool expected)
        {
            Assert.AreEqual(expected, ClaimResubmissionRules.IsCorrectable(status, reason, submissions));
        }

        [TestMethod]
        public void BlockOf_NotProcessed_IsBlocked()
        {
            Assert.AreEqual(ClaimResubmitBlock.NotProcessed, ClaimResubmissionRules.BlockOf(ClaimStatus.Submitted, hasCorrectableLine: true));
            Assert.AreEqual(ClaimResubmitBlock.NotProcessed, ClaimResubmissionRules.BlockOf(ClaimStatus.HandledManually, hasCorrectableLine: true));
        }

        [TestMethod]
        public void BlockOf_NothingToCorrect_IsBlocked()
        {
            Assert.AreEqual(ClaimResubmitBlock.NothingToCorrect, ClaimResubmissionRules.BlockOf(ClaimStatus.Processed, hasCorrectableLine: false));
            Assert.IsNull(ClaimResubmissionRules.BlockOf(ClaimStatus.Processed, hasCorrectableLine: true));
        }

        [TestMethod]
        public void ReasonText_IsPlainDutchForEveryReason()
        {
            Assert.IsNull(ClaimResubmissionRules.ReasonText(null));
            foreach (var reason in Enum.GetValues<RejectionReason>())
                Assert.IsFalse(string.IsNullOrWhiteSpace(ClaimResubmissionRules.ReasonText(reason)), reason.ToString());
        }

        // A corrected policy number sends the claim to the insurer again.
        [TestMethod]
        public async Task ResubmitAsync_InvalidPolicyNumber_StoresNewNumberAndSetsClaimSubmitted()
        {
            var rejected = Line(ClaimLineStatus.Rejected, RejectionReason.InvalidPolicyNumber);
            var reimbursed = Line(ClaimLineStatus.Reimbursed, reimbursed: 100m);
            var claim = ClaimWith(ClaimStatus.Processed, rejected, reimbursed);

            await _sut.ResubmitAsync(ClaimId, " POL-OK ");

            Assert.AreEqual(ClaimStatus.Submitted, claim.Status);
            Assert.AreEqual("enc:POL-OK", claim.EncryptedPolicyNumber);
            Assert.AreEqual(ClaimLineStatus.Pending, rejected.Status);
            Assert.IsNull(rejected.RejectionReason);
            Assert.IsNull(rejected.ReimbursedAmount);
            Assert.AreEqual(2, rejected.SubmissionCount);
            // A line that was reimbursed in full is not sent again.
            Assert.AreEqual(ClaimLineStatus.Reimbursed, reimbursed.Status);
            Assert.AreEqual(1, reimbursed.SubmissionCount);
            _repositoryMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        // Other reasons, or a claim that was already sent again, cannot be corrected.
        [TestMethod]
        [DataRow(RejectionReason.MaximumReached, 1)]
        [DataRow(RejectionReason.PolicyCondition, 1)]
        [DataRow(RejectionReason.InvalidPolicyNumber, 2)]
        public async Task ResubmitAsync_NotCorrectable_ThrowsAndChangesNothing(RejectionReason reason, int submissions)
        {
            var line = Line(ClaimLineStatus.Rejected, reason, submissions);
            var claim = ClaimWith(ClaimStatus.Processed, line);

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.ResubmitAsync(ClaimId, "POL-OK"));

            Assert.AreEqual(ClaimStatus.Processed, claim.Status);
            Assert.AreEqual(ClaimLineStatus.Rejected, line.Status);
            _repositoryMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        }

        [TestMethod]
        public async Task ResubmitAsync_ClaimNotProcessed_Throws()
        {
            ClaimWith(ClaimStatus.Submitted, Line(ClaimLineStatus.Pending, reimbursed: null));

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.ResubmitAsync(ClaimId, "POL-OK"));
        }

        [TestMethod]
        public async Task ResubmitAsync_SameOrEmptyPolicyNumber_ThrowsArgumentException()
        {
            ClaimWith(ClaimStatus.Processed, Line(ClaimLineStatus.Rejected, RejectionReason.InvalidPolicyNumber));

            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _sut.ResubmitAsync(ClaimId, "pol-wrong"));
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _sut.ResubmitAsync(ClaimId, "  "));
            _repositoryMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        }

        [TestMethod]
        public async Task ResubmitAsync_UnknownClaim_ThrowsKeyNotFound()
        {
            _repositoryMock.Setup(r => r.GetForResubmissionAsync(ClaimId)).ReturnsAsync((Claim?)null);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => _sut.ResubmitAsync(ClaimId, "POL-OK"));
        }

        [TestMethod]
        public async Task HandleManuallyAsync_RejectedClaim_SetsHandledManually()
        {
            var claim = ClaimWith(ClaimStatus.Processed, Line(ClaimLineStatus.Rejected, RejectionReason.MaximumReached));

            await _sut.HandleManuallyAsync(ClaimId);

            Assert.AreEqual(ClaimStatus.HandledManually, claim.Status);
            _repositoryMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [TestMethod]
        public async Task HandleManuallyAsync_FullyReimbursedOrNotProcessed_Throws()
        {
            ClaimWith(ClaimStatus.Processed, Line(ClaimLineStatus.Reimbursed, reimbursed: 100m));
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.HandleManuallyAsync(ClaimId));

            ClaimWith(ClaimStatus.Submitted, Line(ClaimLineStatus.Pending, reimbursed: null));
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.HandleManuallyAsync(ClaimId));
        }

        // The reason in plain text, and what the client may offer.
        [TestMethod]
        public async Task GetDetailsAsync_RejectedForPolicyNumber_ShowsTextAndAllowsResubmit()
        {
            _repositoryMock.Setup(r => r.GetDetailsAsync(ClaimId)).ReturnsAsync(new ClaimDetailsDTO
            {
                Id = ClaimId,
                Status = ClaimStatus.Processed,
                PolicyNumber = "POL-WRONG",
                ClaimLines =
                [
                    new ClaimLineDetailsDTO
                    {
                        id = 1, SubmittedAmount = 100m, ReimbursedAmount = 0m, Status = ClaimLineStatus.Rejected,
                        RejectionReasonCode = RejectionReason.InvalidPolicyNumber, SubmissionCount = 1
                    }
                ]
            });

            var details = await _sut.GetDetailsAsync(ClaimId);

            Assert.IsNotNull(details);
            Assert.IsTrue(details.CanResubmit);
            Assert.IsTrue(details.CanHandleManually);
            Assert.IsTrue(details.ClaimLines[0].CanBeCorrected);
            Assert.AreEqual(ClaimResubmissionRules.ReasonText(RejectionReason.InvalidPolicyNumber), details.ClaimLines[0].RejectionReason);
        }

        [TestMethod]
        public async Task GetDetailsAsync_RejectedAgain_OnlyAllowsManualHandling()
        {
            _repositoryMock.Setup(r => r.GetDetailsAsync(ClaimId)).ReturnsAsync(new ClaimDetailsDTO
            {
                Id = ClaimId,
                Status = ClaimStatus.Processed,
                PolicyNumber = "POL-X",
                ClaimLines =
                [
                    new ClaimLineDetailsDTO
                    {
                        id = 1, SubmittedAmount = 100m, ReimbursedAmount = 0m, Status = ClaimLineStatus.Rejected,
                        RejectionReasonCode = RejectionReason.InvalidPolicyNumber, SubmissionCount = 2
                    }
                ]
            });

            var details = await _sut.GetDetailsAsync(ClaimId);

            Assert.IsNotNull(details);
            Assert.IsFalse(details.CanResubmit);
            Assert.IsTrue(details.CanHandleManually);
        }

        [TestMethod]
        public void Summarize_NamesWhatHappenedToTheLines()
        {
            Assert.IsNull(Claim.SummarizeOutcome([]));
            Assert.IsNull(Claim.SummarizeOutcome([ClaimLineStatus.Pending]));
            Assert.AreEqual("1 van 1 behandeling volledig vergoed",
                Claim.SummarizeOutcome([ClaimLineStatus.Reimbursed]));
            Assert.AreEqual("2 van 4 behandelingen volledig vergoed, 1 gedeeltelijk vergoed, 1 afgewezen",
                Claim.SummarizeOutcome([ClaimLineStatus.Reimbursed, ClaimLineStatus.Reimbursed, ClaimLineStatus.PartiallyReimbursed, ClaimLineStatus.Rejected]));
            Assert.AreEqual("0 van 2 behandelingen volledig vergoed, 1 afgewezen, 1 in afwachting",
                Claim.SummarizeOutcome([ClaimLineStatus.Rejected, ClaimLineStatus.Pending]));
        }
    }
}
