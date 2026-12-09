using Server.Models.Claims;
using Server.Models.Enums.Claims;

namespace Server.Tests.Tests.Unit.Claims
{
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimSubmissionRulesTests
    {
        [TestMethod]
        [DataRow(true, ClaimStatus.ReadyToSend, 1, false, ClaimSubmitBlock.AlreadySubmitted)]
        [DataRow(true, ClaimStatus.ToReview, 1, false, ClaimSubmitBlock.AlreadySubmitted)]
        [DataRow(false, ClaimStatus.ToReview, 1, false, ClaimSubmitBlock.NotReadyToSend)]
        [DataRow(false, ClaimStatus.Processed, 1, false, ClaimSubmitBlock.NotReadyToSend)]
        [DataRow(false, ClaimStatus.ReadyToSend, 0, false, ClaimSubmitBlock.NoTreatments)]
        [DataRow(false, ClaimStatus.ReadyToSend, 2, true, ClaimSubmitBlock.TreatmentWithoutCode)]
        public void BlockOf_ClaimThatMayNotBeSent_ReturnsTheFirstReason(
            bool isSubmitted, ClaimStatus status, int lineCount, bool hasTreatmentWithoutCode, ClaimSubmitBlock expected)
        {
            Assert.AreEqual(expected, ClaimSubmissionRules.BlockOf(isSubmitted, status, lineCount, hasTreatmentWithoutCode));
        }

        [TestMethod]
        public void BlockOf_ReviewedClaimWithCodedTreatments_MayBeSent()
        {
            Assert.IsNull(ClaimSubmissionRules.BlockOf(false, ClaimStatus.ReadyToSend, 2, false));
        }

        [TestMethod]
        [DataRow(ClaimSubmitBlock.AlreadySubmitted, "Declaratie 4 is al ingediend.")]
        [DataRow(ClaimSubmitBlock.NotReadyToSend, "Declaratie 4 is nog niet klaar om te versturen.")]
        [DataRow(ClaimSubmitBlock.NoTreatments, "Declaratie 4 heeft geen behandelingen.")]
        [DataRow(ClaimSubmitBlock.TreatmentWithoutCode, "Declaratie 4 heeft een behandeling zonder behandelcode.")]
        public void MessageFor_NamesTheClaimAndTheReason(ClaimSubmitBlock block, string expected)
        {
            Assert.AreEqual(expected, ClaimSubmissionRules.MessageFor(4, block));
        }
    }
}
