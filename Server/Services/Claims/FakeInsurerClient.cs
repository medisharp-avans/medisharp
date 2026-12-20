using System.Net;
using Server.Models.DTO.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;

namespace Server.Services.Claims
{
    /// <summary>
    /// Stand-in for the insurer API, used while there is no real one (InsurerOptions.UseFake). It answers in the shape
    /// of the API and decides with fixed rules, so the same line always gets the same answer:
    /// <list type="bullet">
    /// <item>An empty policy number or treatment code, or an amount of 0 or less: 400, as the API does.</item>
    /// <item>A policy number with "ONGELDIG" in it: nothing reimbursed, reason "polisnummer ongeldig".</item>
    /// <item>An amount above <see cref="MaximumAmount"/>: the maximum is reimbursed, reason "maximum bereikt".</item>
    /// <item>Otherwise a fixed score of the policy number and treatment code: 1 in 10 lines is rejected and
    /// 2 in 10 get <see cref="PartialPercentage"/>%, both with reason "polisvoorwaarde"; the rest is reimbursed in full.</item>
    /// </list>
    /// </summary>
    public class FakeInsurerClient : IInsurerClient
    {
        public const decimal MaximumAmount = 1000m;
        public const decimal PartialPercentage = 80m;

        /// <inheritdoc />
        public Task<InsurerClaimResponseDTO> SubmitAsync(InsurerClaimRequestDTO request, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(request.PolicyNumber) || string.IsNullOrWhiteSpace(request.TreatmentCode) || request.Amount <= 0)
                throw new InsurerException("The insurer API answered 400.", HttpStatusCode.BadRequest);

            var (reimbursed, reason) = Decide(request);
            return Task.FromResult(new InsurerClaimResponseDTO(request.PolicyNumber, request.TreatmentCode, request.Amount, reimbursed, reason));
        }

        private static (decimal Reimbursed, RejectionReason? Reason) Decide(InsurerClaimRequestDTO request)
        {
            if (request.PolicyNumber.Contains("ONGELDIG", StringComparison.OrdinalIgnoreCase))
                return (0m, RejectionReason.InvalidPolicyNumber);

            if (request.Amount > MaximumAmount)
                return (MaximumAmount, RejectionReason.MaximumReached);

            return Score(request.PolicyNumber + request.TreatmentCode) switch
            {
                0 => (0m, RejectionReason.PolicyCondition),
                1 or 2 => (Math.Round(request.Amount * PartialPercentage / 100m, 2), RejectionReason.PolicyCondition),
                _ => (request.Amount, (RejectionReason?)null)
            };
        }

        /// <summary>A number from 0 to 9 that is the same on every run (string.GetHashCode is not).</summary>
        public static int Score(string value) => value.Sum(c => c) % 10;
    }
}
