namespace Server.Data.DevelopmentSeed;

// Claims, claim lines and batches (DEC-01).
internal sealed partial class DevelopmentSeedBuilder
{
    // Number of treatments per claim, repeated over all claims.
    private static readonly int[] LinesPerClaim = [1, 1, 2, 1, 1, 3, 1, 2, 1, 1];

    // What the insurer answered per claim line of a processed claim, repeated over all lines.
    private static readonly Outcome[] ProcessedOutcomes =
        [Outcome.Full, Outcome.Full, Outcome.Partial, Outcome.Full, Outcome.Rejected, Outcome.Full, Outcome.Full, Outcome.Resubmitted, Outcome.Partial, Outcome.Full];

    // Claims that a person took out of the automatic flow, because the insurer will never accept them.
    private static readonly Outcome[] ManualOutcomes = [Outcome.InvalidPolicy, Outcome.InvalidRequest, Outcome.Rejected];

    private enum Outcome { Full, Resubmitted, Partial, Rejected, InvalidPolicy, InvalidRequest }

    // The fake insurer reimburses at most this amount per line and 80% when the policy conditions only partly cover the care.
    private const decimal InsurerMaximum = Services.Claims.FakeInsurerClient.MaximumAmount;
    private const decimal PartialFraction = Services.Claims.FakeInsurerClient.PartialPercentage / 100m;

    /// <summary>Completed appointments that are not claimed or invoiced yet, oldest first, per patient.</summary>
    private readonly Dictionary<Patient, List<Appointment>> _unclaimed = [];
    private readonly List<Claim> _claims = [];
    private int _invoiceCount;

    private void AddClaims()
    {
        foreach (var group in _appointments.Where(a => a.Status == AppointmentStatus.Voltooid).GroupBy(a => a.Patient))
            _unclaimed[group.Key] = [.. group.OrderBy(a => a.StartTime)];

        var insured = _patients.Where(p => p.HasInsurance).ToList();

        // 100 claims. The oldest appointments go to the claims that are furthest in the process,
        // the newest to the claims that still wait for a review. 30 are ready to send, so batches of 10 can be sent three times
        // (TC-DEC-01_5, "10 of 25").
        (ClaimStatus Status, int Count, bool Oldest, int BatchSize)[] plan =
        [
            (ClaimStatus.Processed, 30, true, 8),
            (ClaimStatus.HandledManually, 8, true, 8),
            (ClaimStatus.Submitted, 12, true, 6),
            (ClaimStatus.ReadyToSend, 30, false, 0),
            (ClaimStatus.ToReview, 20, false, 0)
        ];

        var cursor = 0;
        var claimNumber = 0;
        foreach (var (status, count, oldest, batchSize) in plan)
        {
            var group = new List<Claim>();
            for (var n = 0; n < count; n++, claimNumber++)
            {
                var (patient, appointments) = TakeAppointments(insured, ref cursor, LinesPerClaim[claimNumber % LinesPerClaim.Length], oldest);
                if (patient is null)
                    break; // no completed appointments left to claim

                group.Add(NewClaim(patient, appointments, status, claimNumber));
            }

            if (batchSize > 0)
                SendInBatches(group, batchSize, status);

            _claims.AddRange(group);
        }
    }

    /// <summary>Takes up to <paramref name="count"/> unclaimed appointments of the next patient that still has any.</summary>
    private (Patient? Patient, List<Appointment> Appointments) TakeAppointments(List<Patient> patients, ref int cursor, int count, bool oldest)
    {
        for (var attempt = 0; attempt < patients.Count; attempt++)
        {
            var patient = patients[cursor++ % patients.Count];
            if (!_unclaimed.TryGetValue(patient, out var available) || available.Count == 0)
                continue;

            var taken = oldest ? available.Take(count).ToList() : available.TakeLast(count).ToList();
            foreach (var appointment in taken)
                available.Remove(appointment);
            return (patient, taken);
        }

        return (null, []);
    }

    private Claim NewClaim(Patient patient, List<Appointment> appointments, ClaimStatus status, int claimNumber)
    {
        var createdAt = Min(_now.AddHours(-1), appointments.Max(a => a.EndTime).AddDays(1));
        var lines = appointments.Select((appointment, index) => status switch
        {
            ClaimStatus.Processed => AnsweredLine(patient, appointment, ProcessedOutcomes[(claimNumber + index) % ProcessedOutcomes.Length]),
            ClaimStatus.HandledManually => AnsweredLine(patient, appointment, ManualOutcomes[(claimNumber + index) % ManualOutcomes.Length], submissionCount: 1 + claimNumber % 2),
            // One of every four claims with several lines is only partly answered by the insurer (it stays "Ingediend").
            ClaimStatus.Submitted when index == 0 && appointments.Count > 1 && claimNumber % 4 == 0 => AnsweredLine(patient, appointment, Outcome.Full),
            ClaimStatus.Submitted => new ClaimLine { Appointment = appointment, SubmittedAmount = Cost(appointment), SubmissionCount = 1 },
            _ => new ClaimLine { Appointment = appointment, SubmittedAmount = Cost(appointment) }
        }).ToList();

        var claim = new Claim
        {
            Patient = patient,
            EncryptedPolicyNumber = encryption.Encrypt(_policyNumbers[patient], ClaimPolicyNumberPurpose),
            Status = status,
            CreatedAt = createdAt,
            LastModifiedAt = status == ClaimStatus.ToReview ? createdAt : Min(_now.AddMinutes(-30), createdAt.AddHours(20)),
            // A claim that is reviewed has a reviewer; only claims waiting for a review have none.
            ReviewedBy = status == ClaimStatus.ToReview ? null : _employees[claimNumber % _employees.Count],
            ClaimLines = lines
        };
        db.Claims.Add(claim);
        return claim;
    }

    /// <summary>A claim line that the insurer answered, in the same way as ClaimProcessingService stores the answer.</summary>
    private ClaimLine AnsweredLine(Patient patient, Appointment appointment, Outcome outcome, int submissionCount = 1)
    {
        var cost = Cost(appointment);

        // The same rules as the fake insurer: an invalid policy number first, then the maximum amount.
        if (outcome is Outcome.Full or Outcome.Resubmitted or Outcome.Partial or Outcome.Rejected)
        {
            if (_policyNumbers[patient].Contains("ONGELDIG", StringComparison.OrdinalIgnoreCase))
                outcome = Outcome.InvalidPolicy;
            else if (cost > InsurerMaximum)
                return AnsweredLine(appointment, cost, InsurerMaximum, RejectionReason.MaximumReached, submissionCount);
        }

        return outcome switch
        {
            Outcome.Full => AnsweredLine(appointment, cost, cost, null, submissionCount),
            // Rejected at first (see the invoice that follows) and accepted after it was sent again.
            Outcome.Resubmitted => AnsweredLine(appointment, cost, cost, null, 2),
            Outcome.Partial => AnsweredLine(appointment, cost, Math.Round(cost * PartialFraction, 2), RejectionReason.PolicyCondition, submissionCount),
            Outcome.Rejected => AnsweredLine(appointment, cost, 0m, RejectionReason.PolicyCondition, submissionCount),
            Outcome.InvalidPolicy => AnsweredLine(appointment, cost, 0m, RejectionReason.InvalidPolicyNumber, submissionCount),
            _ => AnsweredLine(appointment, cost, 0m, RejectionReason.InvalidRequest, submissionCount)
        };
    }

    private static ClaimLine AnsweredLine(Appointment appointment, decimal cost, decimal reimbursed, RejectionReason? reason, int submissionCount) => new()
    {
        Appointment = appointment,
        SubmittedAmount = cost,
        ReimbursedAmount = reimbursed,
        RejectionReason = reason,
        Status = reimbursed == cost ? ClaimLineStatus.Reimbursed : reimbursed == 0m ? ClaimLineStatus.Rejected : ClaimLineStatus.PartiallyReimbursed,
        SubmissionCount = submissionCount
    };

    /// <summary>Puts the claims in batches (max 10 per batch, DEC-01) that were sent after the claims were created.</summary>
    private void SendInBatches(List<Claim> claims, int batchSize, ClaimStatus status)
    {
        foreach (var (chunk, index) in claims.Chunk(batchSize).Select((chunk, index) => (chunk, index)))
        {
            var submittedAt = Min(_now.AddMinutes(-45), chunk.Max(c => c.CreatedAt).AddDays(1).AddHours(2));
            var batch = new ClaimBatch { SentBy = _employees[index % _employees.Count], SubmittedAt = submittedAt };

            foreach (var claim in chunk)
            {
                claim.Batch = batch;
                // Handled by the insurer a day later (or not yet, for a claim that is still "Ingediend").
                claim.LastModifiedAt = status == ClaimStatus.Submitted ? submittedAt : Min(_now.AddMinutes(-15), submittedAt.AddHours(20));
                foreach (var line in claim.ClaimLines.Where(l => l.SubmissionCount > 0))
                    line.SubmittedAt = submittedAt;
            }
        }
    }


    private static decimal Cost(Appointment appointment) => appointment.TreatmentCodeDetails.Cost;

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
