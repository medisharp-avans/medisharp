using System.Net;
using Server.Models.DTO.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Services;
using Server.Services.Claims;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;

namespace Server.Tests.Tests.Unit.Claims
{
    /// <summary>
    /// The rules of the stand-in insurer (DEC-01), so its answers are predictable in a demo.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class FakeInsurerClientTests : TestBase
    {
        private readonly FakeInsurerClient _sut = new();

        /// <summary>A policy number whose score with the treatment code is the wanted score.</summary>
        private static string PolicyWithScore(string treatmentCode, int score)
        {
            for (var number = 0; ; number++)
            {
                var policy = $"POL{number:000000}";
                if (FakeInsurerClient.Score(policy + treatmentCode) == score)
                    return policy;
            }
        }

        [TestMethod]
        public async Task SubmitAsync_AnswersInTheShapeOfTheApi()
        {
            var request = new InsurerClaimRequestDTO(PolicyWithScore("ABC123", 5), "ABC123", 100m);

            var answer = await _sut.SubmitAsync(request);

            Assert.AreEqual(request.PolicyNumber, answer.PolicyNumber);
            Assert.AreEqual("ABC123", answer.TreatmentCode);
            Assert.AreEqual(100m, answer.SubmittedAmount);
        }

        [TestMethod]
        [DataRow(3)]
        [DataRow(9)]
        public async Task SubmitAsync_MostLines_AreReimbursedInFull(int score)
        {
            var answer = await _sut.SubmitAsync(new(PolicyWithScore("ABC123", score), "ABC123", 100m));

            Assert.AreEqual(100m, answer.ReimbursedAmount);
            Assert.IsNull(answer.Reason);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        public async Task SubmitAsync_SomeLines_ArePartlyReimbursedByPolicyCondition(int score)
        {
            var answer = await _sut.SubmitAsync(new(PolicyWithScore("ABC123", score), "ABC123", 100m));

            Assert.AreEqual(80m, answer.ReimbursedAmount);
            Assert.AreEqual(RejectionReason.PolicyCondition, answer.Reason);
        }

        [TestMethod]
        public async Task SubmitAsync_OneInTenLines_IsRejectedByPolicyCondition()
        {
            var answer = await _sut.SubmitAsync(new(PolicyWithScore("ABC123", 0), "ABC123", 100m));

            Assert.AreEqual(0m, answer.ReimbursedAmount);
            Assert.AreEqual(RejectionReason.PolicyCondition, answer.Reason);
        }

        [TestMethod]
        public async Task SubmitAsync_AmountAboveTheMaximum_ReimbursesTheMaximum()
        {
            var answer = await _sut.SubmitAsync(new("ABC123456", "ABC123", 1500m));

            Assert.AreEqual(FakeInsurerClient.MaximumAmount, answer.ReimbursedAmount);
            Assert.AreEqual(RejectionReason.MaximumReached, answer.Reason);
        }

        [TestMethod]
        public async Task SubmitAsync_InvalidPolicyNumber_ReimbursesNothing()
        {
            var answer = await _sut.SubmitAsync(new("POLIS-ONGELDIG-1", "ABC123", 100m));

            Assert.AreEqual(0m, answer.ReimbursedAmount);
            Assert.AreEqual(RejectionReason.InvalidPolicyNumber, answer.Reason);
        }

        [TestMethod]
        [DataRow("", "ABC123", 100)]
        [DataRow("ABC123456", " ", 100)]
        [DataRow("ABC123456", "ABC123", 0)]
        public async Task SubmitAsync_InvalidInput_AnswersBadRequest(string policyNumber, string treatmentCode, int amount)
        {
            var ex = await Assert.ThrowsAsync<InsurerException>(() => _sut.SubmitAsync(new(policyNumber, treatmentCode, amount)));

            Assert.AreEqual(HttpStatusCode.BadRequest, ex.StatusCode);
        }

        [TestMethod]
        public async Task SubmitAsync_SameLine_AlwaysGetsTheSameAnswer()
        {
            var request = new InsurerClaimRequestDTO("DEV-POLIS-0001", "DER001", 60m);

            var first = await _sut.SubmitAsync(request);
            var second = await new FakeInsurerClient().SubmitAsync(request);

            Assert.AreEqual(first, second);
        }
    }
}
