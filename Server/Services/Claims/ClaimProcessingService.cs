using System.Net;
using Server.Repositories.Interfaces;
using Server.Repositories.Interfaces.Claims;
using Server.Services.Interfaces;
using Server.Services.Interfaces.Claims;

namespace Server.Services.Claims
{
    /// <inheritdoc />
    public class ClaimProcessingService(
        IClaimRepository _repository,
        IInsurerClient _insurer,
        TimeProvider _timeProvider,
        ILogger<ClaimProcessingService> _logger,
        IEncryptionService _encryptionService,
        IClaimService claimService) : IClaimProcessingService
    {

        private const string PatientPolicyNumberPurpose = "PatientPolicyNumbers";
        private const string ClaimPolicyNumberPurpose = "ClaimPolicyNumbers";

        /// <inheritdoc />
        public async Task<int> ProcessAwaitingLinesAsync(CancellationToken cancellationToken = default)
        {
            var lines = await _repository.GetLinesAwaitingInsurerAsync();
            var answered = 0;

            foreach (var line in lines)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!await TrySendAsync(line, cancellationToken))
                    continue;

                UpdateClaim(line.Claim);
                await claimService.StageInvoiceForPartialReimbursementAsync(line);
                // Save the insurer's answer and its draft invoice in the same database operation.
                await _repository.SaveChangesAsync();
                answered++;
            }

            return answered;
        }

        /// <summary>Sends one line and applies the answer. False when the insurer gave no answer.</summary>
        private async Task<bool> TrySendAsync(ClaimLine line, CancellationToken cancellationToken)
        {
            var treatmentCode = line.Appointment.TreatmentCode;
            if (string.IsNullOrWhiteSpace(treatmentCode))
            {
                _logger.LogWarning("Claim line {LineId} has no treatment code and is not sent to the insurer.", line.Id);
                return false;
            }

            try
            {
                var answer = await _insurer.SubmitAsync(
                    new InsurerClaimRequestDTO(_encryptionService.Decrypt(line.Claim.EncryptedPolicyNumber, ClaimPolicyNumberPurpose), treatmentCode, line.SubmittedAmount), cancellationToken);
                Apply(line, answer.ReimbursedAmount, answer.Reason);
                return true;
            }
            catch (InsurerException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                // 404 = the insurer does not know the policy number.
                Apply(line, 0m, RejectionReason.InvalidPolicyNumber);
                return true;
            }
            catch (InsurerException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
            {
                // Sending the same line again gives the same 400, so it is rejected and handled by hand.
                Apply(line, 0m, RejectionReason.InvalidRequest);
                return true;
            }
            catch (InsurerException ex)
            {
                _logger.LogWarning(ex, "Claim line {LineId} was not answered by the insurer and stays pending.", line.Id);
                return false;
            }
        }

        /// <summary>Stores the reimbursed amount and derives the line status from it.</summary>
        private static void Apply(ClaimLine line, decimal reimbursedAmount, RejectionReason? reason)
        {
            var reimbursed = Math.Clamp(reimbursedAmount, 0m, line.SubmittedAmount);
            line.ReimbursedAmount = reimbursed;

            if (reimbursed == line.SubmittedAmount)
            {
                line.Status = ClaimLineStatus.Reimbursed;
                line.RejectionReason = null;
                return;
            }

            line.Status = reimbursed == 0m ? ClaimLineStatus.Rejected : ClaimLineStatus.PartiallyReimbursed;
            line.RejectionReason = reason ?? RejectionReason.PolicyCondition;
        }

        /// <summary>A claim is processed once the insurer answered all of its lines.</summary>
        private void UpdateClaim(Claim claim)
        {
            claim.LastModifiedAt = _timeProvider.GetUtcNow().UtcDateTime;
            if (claim.ClaimLines.All(l => l.Status != ClaimLineStatus.Pending))
                claim.Status = ClaimStatus.Processed;
        }
    }
}
