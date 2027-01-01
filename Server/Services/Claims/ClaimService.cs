using Server.Repositories.Interfaces;
using Server.Repositories.Interfaces.Claims;
using Server.Extensions;
using Server.Services.Interfaces;
using Server.Services.Interfaces.Claims;

namespace Server.Services.Claims
{
    public class ClaimService(
        IClaimRepository _repository,
        IEncryptionService _encryptionService,
        IConfiguration configuration) : IClaimService
    {
        private const string PatientPolicyNumberPurpose = "PatientPolicyNumbers";
        private const string ClaimPolicyNumberPurpose = "ClaimPolicyNumbers";
        /// <inheritdoc />
        public async Task<PagedResult<ClaimOverviewDTO>> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null, ClaimOutcome? outcome = null)
        {
            var (items, totalCount) = await _repository.GetOverviewPageAsync(query, status, outcome);

            var decryptedItems = items.Select(item => item with
            {
                PolicyNumber = string.IsNullOrWhiteSpace(item.PolicyNumber)
                    ? item.PolicyNumber
                    : _encryptionService.Decrypt(item.PolicyNumber, ClaimPolicyNumberPurpose)})
                .ToList();

            return new PagedResult<ClaimOverviewDTO>
            {
                Items = decryptedItems,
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
                // "Ingediend" until the insurer answered all lines (ClaimProcessingService).
                claim.Status = ClaimStatus.Submitted;
                claim.LastModifiedAt = now;

                foreach (var line in claim.ClaimLines)
                {
                    line.SubmittedAmount = line.SubmittedAmount == 0m
                        ? TreatmentCodeOf(line).Cost
                        : line.SubmittedAmount;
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

        /// <inheritdoc />
        /// <inheritdoc />
        public async Task<ClaimDetailsDTO?> GetDetailsAsync(int claimId)
        {
            var claim = await _repository.GetDetailsAsync(claimId);

            if (claim is null)
                return null;

            var patientInvoicingEnabled = configuration.IsFeatureEnabled(Feature.PatientInvoicing);
            var lines = claim.ClaimLines
                .Select(line => line with
                {
                    RejectionReason = ClaimResubmissionRules.ReasonText(line.RejectionReasonCode),
                    CanBeCorrected = claim.Status == ClaimStatus.Processed
                        && ClaimResubmissionRules.IsCorrectable(line.Status, line.RejectionReasonCode, line.SubmissionCount),
                    CanPreparePatientInvoice = patientInvoicingEnabled && !line.HasPatientInvoice
                        && CanInvoiceZeroReimbursement(line.Status, line.ReimbursedAmount, line.SubmittedAmount, line.RejectionReasonCode)
                })
                .ToList();

            return claim with
            {
                OutcomeSummary = Claim.SummarizeOutcome(lines.Select(l => l.Status).ToList()),
                CanResubmit = ClaimResubmissionRules.BlockOf(claim.Status, lines.Any(l => l.CanBeCorrected)) is null,
                CanHandleManually = ClaimResubmissionRules.CanHandleManually(
                    claim.Status, lines.Any(l => ClaimResubmissionRules.IsNotFullyReimbursed(l.Status))),
                CreatedAt = ConvertDateTimeTo.DutchTime(claim.CreatedAt),
                LastModifiedAt = ConvertDateTimeTo.DutchTime(claim.LastModifiedAt),
                SubmittedAt = claim.SubmittedAt.HasValue
                    ? ConvertDateTimeTo.DutchTime(claim.SubmittedAt.Value)
                    : null,
                PolicyNumber = string.IsNullOrWhiteSpace(claim.PolicyNumber)
                    ? claim.PolicyNumber
                    : _encryptionService.Decrypt(
                        claim.PolicyNumber,
                        ClaimPolicyNumberPurpose),
                ClaimLines = lines
                    .Select(line => line with
                    {
                        AppointmentStartTime = ConvertDateTimeTo.DutchTime(line.AppointmentStartTime),
                        AppointmentEndTime = ConvertDateTimeTo.DutchTime(line.AppointmentEndTime),
                        SubmittedAt = line.SubmittedAt.HasValue
                            ? ConvertDateTimeTo.DutchTime(line.SubmittedAt.Value)
                            : null
                    })
                    .ToList()
            };
        }

        /// <inheritdoc />
        public async Task ResubmitAsync(int claimId, string policyNumber)
        {
            var newPolicyNumber = policyNumber?.Trim();
            if (string.IsNullOrEmpty(newPolicyNumber))
                throw new ArgumentException("Vul het verbeterde polisnummer in.", nameof(policyNumber));

            var claim = await _repository.GetForResubmissionAsync(claimId)
                ?? throw new KeyNotFoundException($"Declaratie {claimId} bestaat niet.");

            var correctable = claim.ClaimLines
                .Where(l => ClaimResubmissionRules.IsCorrectable(l.Status, l.RejectionReason, l.SubmissionCount))
                .ToList();

            if (ClaimResubmissionRules.BlockOf(claim.Status, correctable.Count > 0) is { } block)
                throw new InvalidOperationException(ClaimResubmissionRules.MessageFor(claim.Id, block));

            var currentPolicyNumber = _encryptionService.Decrypt(claim.EncryptedPolicyNumber, ClaimPolicyNumberPurpose);
            if (string.Equals(currentPolicyNumber, newPolicyNumber, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Vul een ander polisnummer in dan het polisnummer dat is afgewezen.", nameof(policyNumber));

            var now = DateTime.UtcNow;
            claim.EncryptedPolicyNumber = _encryptionService.Encrypt(newPolicyNumber, ClaimPolicyNumberPurpose);

            // back to "Ingediend"; ClaimProcessingService sends the pending lines to the insurer again.
            foreach (var line in correctable)
            {
                line.Status = ClaimLineStatus.Pending;
                line.ReimbursedAmount = null;
                line.RejectionReason = null;
                line.SubmittedAt = now;
                line.SubmissionCount++;
            }

            claim.Status = ClaimStatus.Submitted;
            claim.LastModifiedAt = now;

            await _repository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task HandleManuallyAsync(int claimId)
        {
            var claim = await _repository.GetForResubmissionAsync(claimId)
                ?? throw new KeyNotFoundException($"Declaratie {claimId} bestaat niet.");

            if (!ClaimResubmissionRules.CanHandleManually(
                    claim.Status, claim.ClaimLines.Any(l => ClaimResubmissionRules.IsNotFullyReimbursed(l.Status))))
                throw new InvalidOperationException(
                    $"Declaratie {claimId} kan niet handmatig worden afgehandeld: de zorgverzekeraar heeft nog niet geantwoord of alles is vergoed.");

            claim.Status = ClaimStatus.HandledManually;
            claim.LastModifiedAt = DateTime.UtcNow;

            await _repository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public Task PreparePatientInvoiceForRejectedLineAsync(int claimLineId, decimal? confirmedAmount = null) =>
            _repository.ExecuteInTransactionAsync(async () =>
            {
                var line = await _repository.LockClaimLineForInvoicingAsync(claimLineId)
                    ?? throw new KeyNotFoundException("Deze declaratieregel bestaat niet.");

                if (!CanInvoiceZeroReimbursement(line.Status, line.ReimbursedAmount, line.SubmittedAmount, line.RejectionReason))
                    throw new InvalidOperationException("Voor deze declaratieregel kan geen patiëntnota worden klaargezet.");

                if (confirmedAmount.HasValue && confirmedAmount.Value != line.SubmittedAmount)
                    throw new InvalidOperationException("Het notabedrag is gewijzigd. Open de declaratie opnieuw en controleer het nieuwe bedrag.");

                await StageDraftInvoiceAsync(line.AppointmentId, InvoiceReason.NotReimbursed, line.SubmittedAmount);
            });

        private static bool CanInvoiceZeroReimbursement(
            ClaimLineStatus status, decimal? reimbursedAmount, decimal submittedAmount, RejectionReason? rejectionReason) =>
            status == ClaimLineStatus.Rejected && reimbursedAmount == 0m && submittedAmount > 0m
            && rejectionReason is RejectionReason.PolicyCondition or RejectionReason.MaximumReached;

        /// <inheritdoc />
        public async Task<Claim> AddClaimLineAsync(int appointmentId) =>
            await AddClaimLineAsync(await GetCompletedAppointmentAsync(appointmentId));

        /// <inheritdoc />
        public async Task PrepareBillingForCompletedAppointmentAsync(int appointmentId)
        {
            var appointment = await GetCompletedAppointmentAsync(appointmentId);
            if (appointment.HasInsurance || !configuration.IsFeatureEnabled(Feature.PatientInvoicing))
            {
                await AddClaimLineAsync(appointment);
                return;
            }

            await StageDraftInvoiceAsync(appointment.Id, InvoiceReason.NoInsurer, GetTreatmentAmount(appointment.Amount));
        }

        /// <inheritdoc />
        public Task PrepareInvoiceForLateCancellationAsync(Appointment appointment)
        {
            if (!configuration.IsFeatureEnabled(Feature.PatientInvoicing))
                return Task.CompletedTask;

            if (appointment.Status != AppointmentStatus.TeLaatGeannuleerd)
                throw new InvalidOperationException("Deze afspraak is niet te laat geannuleerd.");

            return StageDraftInvoiceAsync(appointment.Id, InvoiceReason.LateCancellation,
                GetTreatmentPrice(appointment.TreatmentCodeDetails?.Cost));
        }

        /// <inheritdoc />
        public Task StageInvoiceForPartialReimbursementAsync(ClaimLine line)
        {
            if (!configuration.IsFeatureEnabled(Feature.PatientInvoicing) ||
                line.Status != ClaimLineStatus.PartiallyReimbursed ||
                line.ReimbursedAmount is not { } reimbursed ||
                ClaimResubmissionRules.IsCorrectable(line.Status, line.RejectionReason, line.SubmissionCount))
                return Task.CompletedTask;

            return StageDraftInvoiceAsync(line.AppointmentId, InvoiceReason.NotReimbursed,
                line.SubmittedAmount - reimbursed);
        }

        private Task StageDraftInvoiceAsync(int appointmentId, InvoiceReason reason, decimal amount) =>
            _repository.StageDraftInvoiceAsync(new Invoice
            {
                Reason = reason,
                Status = InvoiceStatus.Draft,
                InvoiceDateTime = DateTime.UtcNow,
                InvoiceLines = [new InvoiceLine
                {
                    AppointmentId = appointmentId,
                    Amount = amount
                }]
            });

        private async Task<ClaimableAppointment> GetCompletedAppointmentAsync(int appointmentId)
        {
            var appointment = await _repository.GetClaimableAppointmentAsync(appointmentId)
                ?? throw new KeyNotFoundException("Afspraak waarvoor u een claim wilt maken bestaat niet.");

            if (appointment.Status != AppointmentStatus.Voltooid)
                throw new InvalidOperationException("Afspraak is nog niet voltooid.");

            return appointment;
        }

        private Task<Claim> AddClaimLineAsync(ClaimableAppointment appointment)
        {
            var (policyNumber, amount) = GetClaimableDetails(appointment);
            return _repository.AddLineToOpenClaimAsync(appointment.PatientId, policyNumber, appointment.Id, amount);
        }

        /// <inheritdoc />
        public async Task<string> UpdateClaimStatus(int claimId, int userId, UpdateClaimStatusRequestDTO status)
        {
            if (!Enum.IsDefined(status.Status))
                throw new ArgumentException("Ongeldige claimstatus.");

            if (status.Status != ClaimStatus.ToReview &&
                status.Status != ClaimStatus.ReadyToSend)
            {
                throw new ArgumentException("Deze claimstatus mag niet handmatig worden ingesteld.");
            }

            var administrationUser = await _repository.GetAdministrationEmployeeByUserIdAsync(userId);

            if (administrationUser is null)
                throw new UnauthorizedAccessException("De ingelogde gebruiker is geen ziekenhuismedewerker.");

            await _repository.UpdateStatus(claimId, administrationUser.Id, status.Status);

            return status.Status == ClaimStatus.ReadyToSend
                ? administrationUser.User.FullName
                : "Nog niet gecontroleerd";

        }

        /// <inheritdoc />
        public async Task UpdateClaimLineAmount(int claimLineId, int userId, decimal amount)
        {
            var administrationUser = await _repository.GetAdministrationEmployeeByUserIdAsync(userId);

            if (administrationUser is null)
                throw new UnauthorizedAccessException("De ingelogde gebruiker is geen administratieve medewerker.");

            if (amount <= 0)
                throw new ArgumentException(message: "Het getal moet groter zijn dan 0");

            await _repository.UpdateAmount(claimLineId, amount);
        }

        /// <summary>
        /// Checks that the appointment may be claimed and returns the decrypted policy number and the amount to submit.
        /// The database has the final say on double claims (unique index), so that is not checked here.
        /// </summary>
        private (string PolicyNumber, decimal Amount) GetClaimableDetails(ClaimableAppointment appointment)
        {
            if (!appointment.HasInsurance)
                throw new InvalidOperationException("De patiënt heeft geen verzekering.");

            if (string.IsNullOrWhiteSpace(appointment.EncryptedPolicyNumber))
                throw new InvalidOperationException("De patiënt heeft geen polisnummer.");

            var amount = GetTreatmentAmount(appointment.Amount);
            var policyNumber = _encryptionService.Decrypt(
                appointment.EncryptedPolicyNumber,
                PatientPolicyNumberPurpose);

            return (policyNumber, amount);
        }

        private static decimal GetTreatmentPrice(decimal? treatmentPrice) =>
            treatmentPrice ?? throw new InvalidOperationException(
                "De afspraak heeft geen verwijzing met een behandeling en/of daarbijhorend behandelingsbedrag.");

        private static decimal GetTreatmentAmount(decimal? treatmentPrice)
        {
            var amount = GetTreatmentPrice(treatmentPrice);

            if (amount <= 0)
                throw new ArgumentException("De bijbehorende behandeling heeft geen positieve prijs.");

            return amount;
        }

        /// <summary>Throws when a claim may not be sent to the insurer (the rule itself is in ClaimSubmissionRules).</summary>
        private static void EnsureCanBeSubmitted(Claim claim)
        {
            var block = ClaimSubmissionRules.BlockOf(
                isSubmitted: claim.BatchId != null,
                claim.Status,
                claim.ClaimLines.Count,
                hasTreatmentWithoutCode: claim.ClaimLines.Any(l => l.Appointment.TreatmentCodeDetails == null));

            if (block is { } reason)
                throw new InvalidOperationException(ClaimSubmissionRules.MessageFor(claim.Id, reason));
        }

        private static TreatmentCode TreatmentCodeOf(ClaimLine line) => line.Appointment.TreatmentCodeDetails!;

        /// <summary>
        /// What the insurer receives for one claim: only the policy number and per line the code, price and date
        /// (no BSN, address, referral reason or other medical details).
        /// </summary>
        private ClaimSubmissionDTO ToSubmission(Claim claim) => new(
            claim.Id,
            _encryptionService.Decrypt(claim.EncryptedPolicyNumber, ClaimPolicyNumberPurpose),
            [.. claim.ClaimLines.Select(l => new ClaimSubmissionLineDTO(TreatmentCodeOf(l).Code, l.SubmittedAmount, l.Appointment.StartTime))]);
    }
}
