namespace Server.Models.DTO.Responses.Claims
{
    /// <summary>
    /// Result of submitting a batch of claims to the insurer (DEC-01): the new batch and exactly what was sent.
    /// </summary>
    public record ClaimBatchResultDTO(int BatchId, DateTime SubmittedAt, List<ClaimSubmissionDTO> Claims);

    /// <summary>
    /// One claim as it is sent to the insurer. Only what the insurer needs to pay: no BSN, address,
    /// referral reason, questionnaire or treatment description (AC-DEC-01_4).
    /// </summary>
    public record ClaimSubmissionDTO(int ClaimId, string PolicyNumber, List<ClaimSubmissionLineDTO> Lines)
    {
        public decimal TotalAmount => Lines.Sum(l => l.Amount);
    }

    /// <summary>One treatment on a submitted claim: the treatment code, its fixed price and when it was performed.</summary>
    public record ClaimSubmissionLineDTO(string TreatmentCode, decimal Amount, DateTime PerformedAt);
}
