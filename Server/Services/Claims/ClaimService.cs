using Server.Models;
using Server.Models.Claims;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.DTO.Responses.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Repositories.InterFaces;
using Server.Repositories.InterFaces.Claims;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;

namespace Server.Services.Claims
{
    public class ClaimService(IClaimRepository _repository) : IClaimService
    {
        /// <inheritdoc />
        public async Task<PagedResult<ClaimOverviewDTO>> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null)
        {
            var (items, totalCount) = await _repository.GetOverviewPageAsync(query, status);

            return new PagedResult<ClaimOverviewDTO>
            {
                Items = items,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        /// <inheritdoc />
        public Task<int> CountToReviewAsync() => _repository.CountToReviewAsync();

        /// <inheritdoc />
        public async Task<ClaimBatchResultDTO> SubmitBatchAsync(IReadOnlyCollection<int> claimIds, int sentByUserId)
        {
            // The messages end up in the client, so they are in Dutch.
            if (claimIds.Count == 0)
                throw new ArgumentException("Selecteer minstens één declaratie om in te dienen.", nameof(claimIds));

            var ids = claimIds.Distinct().ToList();
            if (ids.Count > ClaimSubmissionRules.MaxClaimsPerBatch)
                throw new ArgumentException(ClaimSubmissionRules.TooManyClaimsMessage(ids.Count), nameof(claimIds));

            var employee = await _repository.GetAdministrationEmployeeByUserIdAsync(sentByUserId)
                ?? throw new InvalidOperationException("Alleen een medewerker van de administratie kan declaraties indienen.");

            var claims = await _repository.GetForSubmissionAsync(ids);

            var missing = ids.Except(claims.Select(c => c.Id)).ToList();
            if (missing.Count > 0)
                throw new KeyNotFoundException($"Declaratie {string.Join(", ", missing)} bestaat niet.");

            // Check every claim first and only then change anything: one wrong claim refuses the whole batch.
            foreach (var claim in claims)
                EnsureCanBeSubmitted(claim);

            var now = DateTime.UtcNow;
            var batch = new ClaimBatch { SentById = employee.Id, SubmittedAt = now };

            foreach (var claim in claims)
            {
                claim.Batch = batch;
                // AC-DEC-01_6: "Ingediend" until the insurer answered all lines (ClaimProcessingService).
                claim.Status = ClaimStatus.Submitted;
                claim.SubmittedAt = now;
                claim.LastModifiedAt = now;

                foreach (var line in claim.ClaimLines)
                {
                    // AC-DEC-01_2: the fixed price of the treatment code is sent, not an amount entered by hand.
                    line.SubmittedAmount = TreatmentCodeOf(line).Cost;
                    line.Status = ClaimLineStatus.Pending;
                    line.SubmittedAt = now;
                    line.SubmissionCount++;
                }
            }

            await _repository.AddBatchAsync(batch);
            // One SaveChanges: either the batch and all claims are stored, or nothing is.
            await _repository.SaveChangesAsync();

            return new ClaimBatchResultDTO(batch.Id, now, [.. claims.Select(ToSubmission)]);
        }

        /// <summary>Throws when a claim may not be sent to the insurer (the rule itself is in ClaimSubmissionRules).</summary>
        private static void EnsureCanBeSubmitted(Claim claim)
        {
            var block = ClaimSubmissionRules.BlockOf(
                isSubmitted: claim.BatchId != null || claim.SubmittedAt != null,
                claim.Status,
                claim.ClaimLines.Count,
                hasTreatmentWithoutCode: claim.ClaimLines.Any(l => l.Appointment.Referral?.TreatmentCodeDetails == null));

            if (block is { } reason)
                throw new InvalidOperationException(ClaimSubmissionRules.MessageFor(claim.Id, reason));
        }

        private static TreatmentCode TreatmentCodeOf(ClaimLine line) => line.Appointment.Referral!.TreatmentCodeDetails;

        /// <summary>
        /// What the insurer receives for one claim: only the policy number and per line the code, price and date
        /// (AC-DEC-01_4: no BSN, address, referral reason or other medical details).
        /// </summary>
        private static ClaimSubmissionDTO ToSubmission(Claim claim) => new(
            claim.Id,
            claim.PolicyNumber,
            [.. claim.ClaimLines.Select(l => new ClaimSubmissionLineDTO(TreatmentCodeOf(l).Code, l.SubmittedAmount, l.Appointment.StartTime))]);
    }
}
