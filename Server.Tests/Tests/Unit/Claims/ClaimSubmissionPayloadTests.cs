using Server.Models.DTO.Claims;
using Server.Models.DTO.Responses;
using Server.Models.DTO.Responses.Claims;

namespace Server.Tests.Tests.Unit.Claims
{
    /// <summary>
    /// AC-DEC-01_4: the claim sent to the insurer holds no medical details. Every field of the sent claim is on an
    /// allow-list, so a new field (for example a diagnosis or the BSN) makes this test fail until it is reviewed.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimSubmissionPayloadTests : TestBase
    {
        private static string[] PropertiesOf(Type type) => [.. type.GetProperties().Select(p => p.Name).Order()];

        [TestMethod]
        [TestCategory("TC-DEC-01_4_1")]
        [DataRow(typeof(ClaimSubmissionDTO), new[] { "ClaimId", "Lines", "PolicyNumber", "TotalAmount" })]
        [DataRow(typeof(ClaimSubmissionLineDTO), new[] { "Amount", "PerformedAt", "TreatmentCode" })]
        [DataRow(typeof(InsurerClaimRequestDTO), new[] { "Amount", "PolicyNumber", "TreatmentCode" })]
        public void SubmissionDtos_ContainOnlyTheAllowedFields(Type type, string[] allowed)
        {
            CollectionAssert.AreEqual(allowed, PropertiesOf(type), $"{type.Name} has fields that are not on the allow-list.");
        }
    }
}
