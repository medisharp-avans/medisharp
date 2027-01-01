using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Exceptions;
using Server.Repositories.Interfaces;
using Server.Repositories.Interfaces.Claims;
using Server.Services.Interfaces;
using System.Linq.Expressions;

namespace Server.Repositories.Claims
{
    public class ClaimRepository(
        AppDbContext context,
        IEncryptionService encryptionService) : Repository<Claim>(context), IClaimRepository
    {
        private const int MaxAddLineAttempts = 3;
        private readonly string _purpose = "ClaimPolicyNumbers";

        /// <inheritdoc />
        public async Task<(List<ClaimOverviewDTO> Items, int TotalCount)> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null, ClaimOutcome? outcome = null)
        {
            var claims = _context.Claims.AsNoTracking();
            if (status is { } wanted) claims = claims.Where(c => c.Status == wanted);

            var rows = ApplySearch(ToOverview(claims), query.Search);
            if (outcome is { } wantedOutcome) rows = rows.Where(r => r.Outcome == wantedOutcome);

            var totalCount = await rows.CountAsync();
            var items = await ApplySort(rows, query.SortBy, query.SortDescending)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        /// <inheritdoc />
        public Task<ClaimDetailsDTO?> GetDetailsAsync(int claimId) =>
            _context.Claims
                .AsNoTracking()
                .Where(c => c.Id == claimId)
                .Select(c => new ClaimDetailsDTO
                {
                    Id = c.Id,
                    PatientName = c.Patient.User.FirstName + " " + (c.Patient.User.NamePrefix == null ? "" : c.Patient.User.NamePrefix + " ") + c.Patient.User.LastName,
                    PolicyNumber = c.EncryptedPolicyNumber,
                    Status = c.Status,
                    ReviewedByName = c.ReviewedBy != null
                        ? c.ReviewedBy.User.FirstName + " " + c.ReviewedBy.User.LastName
                        : null,
                    CreatedAt = c.CreatedAt,
                    SubmittedAt = c.ClaimLines.Min(l => l.SubmittedAt),
                    LastModifiedAt = c.LastModifiedAt,
                    ClaimLines = c.ClaimLines
                        .OrderBy(l => l.Appointment.StartTime)
                        .Select(l => new ClaimLineDetailsDTO
                        {
                            id = l.Id,
                            TreatmentDescription = l.Appointment.TreatmentCodeDetails != null
                                ? l.Appointment.TreatmentCodeDetails.Description
                                : string.Empty,
                            TreatmentCode = l.Appointment.TreatmentCodeDetails != null
                                ? l.Appointment.TreatmentCodeDetails.Code
                                : string.Empty,
                            AppointmentStartTime = l.Appointment.StartTime,
                            AppointmentEndTime = l.Appointment.EndTime,
                            SubmittedAmount = l.SubmittedAmount,
                            ReimbursedAmount = l.ReimbursedAmount,
                            Status = l.Status,
                            RejectionReasonCode = l.RejectionReason,
                            HasPatientInvoice = _context.InvoiceLines.Any(invoiceLine => invoiceLine.AppointmentId == l.AppointmentId),
                            SubmissionCount = l.SubmissionCount,
                            SubmittedAt = l.SubmittedAt
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync();

        /// <inheritdoc />
        public Task<int> CountToReviewAsync() =>
            _context.Claims.CountAsync(c => c.Status == ClaimStatus.ToReview);

        /// <inheritdoc />
        public Task<List<Claim>> GetForSubmissionAsync(IReadOnlyCollection<int> claimIds) =>
            _context.Claims
                .Include(c => c.ClaimLines)
                    .ThenInclude(l => l.Appointment)
                        .ThenInclude(a => a.TreatmentCodeDetails)
                .Where(c => claimIds.Contains(c.Id))
                .AsSplitQuery()
                .ToListAsync();

        /// <inheritdoc />
        public Task<AdministrationEmployee?> GetAdministrationEmployeeByUserIdAsync(int userId) =>
            _context.AdministrationEmployee
                .Include(e => e.User)
                .SingleOrDefaultAsync(e => e.UserId == userId);

        /// <inheritdoc />
        public Task<Claim?> GetForResubmissionAsync(int claimId) =>
            _context.Claims
                .Include(c => c.ClaimLines)
                .FirstOrDefaultAsync(c => c.Id == claimId);

        /// <inheritdoc />
        public Task<List<ClaimLine>> GetLinesAwaitingInsurerAsync() =>
            _context.ClaimLines
                .Include(l => l.Appointment)
                .Include(l => l.Claim)
                    .ThenInclude(c => c.ClaimLines)
                .Where(l => l.Status == ClaimLineStatus.Pending && l.SubmittedAt != null)
                .OrderBy(l => l.SubmittedAt).ThenBy(l => l.Id)
                .AsSplitQuery()
                .ToListAsync();

        /// <inheritdoc />
        public async Task AddBatchAsync(ClaimBatch batch)
        {
            await _context.ClaimBatches.AddAsync(batch);
        }

        /// <summary>
        /// One overview row per claim, with the number of lines, the total and the reviewer.
        /// The full name of a user is not a database column, so it is built from FirstName and LastName here;
        /// that keeps searching and sorting on the name inside the SQL query.
        /// </summary>
        private static IQueryable<ClaimOverviewDTO> ToOverview(IQueryable<Claim> claims) =>
            claims.Select(c => new ClaimOverviewDTO
            {
                Id = c.Id,
                PatientId = c.PatientId,
                // A patient referred by a GP has no account (UserId is null) until it is linked, so the name
                // on the patient comes first and the account name is the fallback, like in ReferralRepository.
                PatientName = c.Patient.FirstName != null && c.Patient.LastName != null
                    ? c.Patient.FirstName + " " + (c.Patient.NamePrefix == null ? "" : c.Patient.NamePrefix + " ") + c.Patient.LastName
                    : c.Patient.User == null ? "" : c.Patient.User.FirstName + " " + (c.Patient.User.NamePrefix == null ? "" : c.Patient.User.NamePrefix + " ") + c.Patient.User.LastName,
                PolicyNumber = c.EncryptedPolicyNumber,
                Status = c.Status,
                LineCount = c.ClaimLines.Count,
                TotalAmount = c.ClaimLines.Sum(l => l.SubmittedAmount),
                // The outcome is only known once the insurer answered (Processed) or the claim is handled by hand.
                // The first condition repeats ClaimResubmissionRules.IsCorrectable; it has to be written out for SQL.
                Outcome = (c.Status != ClaimStatus.Processed && c.Status != ClaimStatus.HandledManually) || !c.ClaimLines.Any()
                    ? (ClaimOutcome?)null
                    : c.Status == ClaimStatus.Processed && c.ClaimLines.Any(l =>
                        (l.Status == ClaimLineStatus.Rejected || l.Status == ClaimLineStatus.PartiallyReimbursed)
                        && l.RejectionReason == RejectionReason.InvalidPolicyNumber
                        && l.SubmissionCount <= ClaimResubmissionRules.MaxSubmissionsPerLine)
                        ? ClaimOutcome.ActionRequired
                        : c.ClaimLines.All(l => l.Status == ClaimLineStatus.Reimbursed)
                            ? ClaimOutcome.FullyReimbursed
                            : c.ClaimLines.All(l => l.Status == ClaimLineStatus.Rejected)
                                ? ClaimOutcome.Rejected
                                : ClaimOutcome.PartiallyReimbursed,
                ReviewedByName = c.ReviewedBy != null ? c.ReviewedBy.User.FirstName + " " + (c.ReviewedBy.User.NamePrefix == null ? "" : c.ReviewedBy.User.NamePrefix + " ") + c.ReviewedBy.User.LastName : null,
                CreatedAt = c.CreatedAt,
                SubmittedAt = c.Batch != null ? c.Batch.SubmittedAt : (DateTime?)null,
                LastModifiedAt = c.LastModifiedAt,
                IsSubmitted = c.BatchId != null,
                HasTreatmentWithoutCode = c.ClaimLines.Any(l => l.Appointment.TreatmentCode == "")
            });

        /// <summary>Keeps the rows whose claim number, patient or reviewer matches the search term.</summary>
        private static IQueryable<ClaimOverviewDTO> ApplySearch(IQueryable<ClaimOverviewDTO> rows, string? search)
        {
            var term = search?.Trim();
            if (string.IsNullOrEmpty(term)) return rows;

            var isNumber = int.TryParse(term, out var claimId);

            return rows.Where(r =>
                (isNumber && r.Id == claimId) ||
                r.PatientName.Contains(term) ||
                (r.ReviewedByName != null && r.ReviewedByName.Contains(term)));
        }

        /// <summary>
        /// Sorts on the chosen column (case-insensitive). Without a known column: on claim number.
        /// The claim number is always the last tie-breaker, so paging is stable.
        /// </summary>
        private static IQueryable<ClaimOverviewDTO> ApplySort(IQueryable<ClaimOverviewDTO> rows, string? sortBy, bool descending)
        {
            IOrderedQueryable<ClaimOverviewDTO> sorted = sortBy?.ToLowerInvariant() switch
            {
                "id" => Order(rows, r => r.Id, descending),
                "patient" => Order(rows, r => r.PatientName, descending),
                "policynumber" => Order(rows, r => r.PolicyNumber, descending),
                // The status is stored as text, so sort on the workflow order instead of the alphabet.
                "status" => Order(rows, r =>
                    r.Status == ClaimStatus.ToReview ? 0 :
                    r.Status == ClaimStatus.ReadyToSend ? 1 :
                    r.Status == ClaimStatus.Submitted ? 2 :
                    r.Status == ClaimStatus.Processed ? 3 : 4, descending),
                // Needs action first, then rejected, partly and fully reimbursed; claims without an outcome come last.
                "outcome" => Order(rows, r =>
                    r.Outcome == ClaimOutcome.ActionRequired ? 0 :
                    r.Outcome == ClaimOutcome.Rejected ? 1 :
                    r.Outcome == ClaimOutcome.PartiallyReimbursed ? 2 :
                    r.Outcome == ClaimOutcome.FullyReimbursed ? 3 : 4, descending),
                "linecount" => Order(rows, r => r.LineCount, descending),
                "totalamount" => Order(rows, r => r.TotalAmount, descending),
                "reviewedby" => Order(rows, r => r.ReviewedByName, descending),
                "createdat" => Order(rows, r => r.CreatedAt, descending),
                // Claims that were never submitted have no date; keep them at the bottom in both directions.
                "submittedat" => descending
                    ? rows.OrderBy(r => r.SubmittedAt == null).ThenByDescending(r => r.SubmittedAt)
                    : rows.OrderBy(r => r.SubmittedAt == null).ThenBy(r => r.SubmittedAt),
                "lastmodifiedat" => Order(rows, r => r.LastModifiedAt, descending),
                // No (known) column: the claim number. The client always sends the column it sorts on.
                _ => Order(rows, r => r.Id, descending)
            };

            return sorted.ThenBy(r => r.Id);
        }

        private static IOrderedQueryable<ClaimOverviewDTO> Order<TKey>(
            IQueryable<ClaimOverviewDTO> rows,
            Expression<Func<ClaimOverviewDTO, TKey>> key,
            bool descending) =>
            descending ? rows.OrderByDescending(key) : rows.OrderBy(key);

        /// <summary>Checks whether the appointment already has a claim line (used to tell a double claim from a plain conflict).</summary>
        private Task<bool> IsAppointmentClaimedAsync(int appointmentId) =>
            _context.ClaimLines.AnyAsync(l => l.AppointmentId == appointmentId);

        /// <summary>Reads one claim line, tracked, with its claim (the status of the claim decides whether the line may change).</summary>
        private Task<ClaimLine?> GetClaimLine(int claimLineId) =>
            _context.ClaimLines
                .Include(cl => cl.Claim)
                .FirstOrDefaultAsync(cl => cl.Id == claimLineId);

        private Task<Claim?> GetClaim(int claimLineId) =>
            _context.ClaimLines
                .Where(cl => cl.Id == claimLineId)
                .Select(cl => cl.Claim)
                .FirstOrDefaultAsync();

        /// <inheritdoc />
        public Task<ClaimableAppointment?> GetClaimableAppointmentAsync(int appointmentId) =>
            _context.Appointments.AsNoTracking()
                .Where(a => a.Id == appointmentId)
                .Select(a => new ClaimableAppointment(
                    Id: a.Id,
                    PatientId: a.PatientId,
                    HasInsurance: a.Patient.HasInsurance,
                    EncryptedPolicyNumber: a.Patient.EncryptedPolicyNumber,
                    Status: a.Status,
                    Amount: a.TreatmentCodeDetails != null ? a.TreatmentCodeDetails.Cost : (decimal?)null))
                .FirstOrDefaultAsync();

        /// <inheritdoc />
        public async Task StageDraftInvoiceAsync(Invoice invoice)
        {
            var appointmentId = invoice.InvoiceLines.Single().AppointmentId;
            if (await _context.InvoiceLines.AnyAsync(line => line.AppointmentId == appointmentId))
                return;

            if (invoice.Reason != InvoiceReason.NotReimbursed && await IsAppointmentClaimedAsync(appointmentId))
                throw new AppointmentAlreadyClaimedException(appointmentId);

            _context.Invoices.Add(invoice);
        }

        /// <inheritdoc />
        public Task<ClaimLine?> LockClaimLineForInvoicingAsync(int claimLineId) =>
            _context.ClaimLines
                .FromSqlInterpolated($"SELECT * FROM dbo.claim_lines WITH (UPDLOCK) WHERE id = {claimLineId}")
                .SingleOrDefaultAsync();

        /// <inheritdoc />
        public async Task<Claim> AddLineToOpenClaimAsync(int patientId, string policyNumber, int appointmentId, decimal amount)
        {
            if (await _context.InvoiceLines.AnyAsync(line => line.AppointmentId == appointmentId))
                throw new InvalidOperationException("Voor deze afspraak is al een patiëntnota aangemaakt.");

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    return await TryAddLineAsync(patientId, policyNumber, appointmentId, amount);
                }
                catch (DbUpdateException) 
                {
                    _context.ChangeTracker.Clear();

                    if (await IsAppointmentClaimedAsync(appointmentId))
                        throw new AppointmentAlreadyClaimedException(appointmentId);

                    if (attempt == MaxAddLineAttempts) throw;
                }
            }
        }

        /// <summary>
        /// One attempt to add a claim line to the open claim (ToReview, fewer than 10 lines) of the patient,
        /// or to a new claim when there is none. AddLineToOpenClaimAsync retries when this fails.
        /// </summary>
        /// <param name="patientId">The ID of the patient the claim belongs to.</param>
        /// <param name="policyNumber">The insurance policy number associated with the claim.</param>
        /// <param name="appointmentId">The ID of the appointment to add to the claim.</param>
        /// <param name="amount">The amount to submit for the appointment.</param>
        /// <returns>The claim containing the newly added claim line.</returns>
        /// <exception cref="DbUpdateException">Another request changed the claim at the same time, or the appointment is already claimed.</exception>
        private async Task<Claim> TryAddLineAsync(int patientId, string policyNumber, int appointmentId, decimal amount)
        {
            var claim = await _context.Claims
                .Include(c => c.ClaimLines)
                .Where(c => c.PatientId == patientId
                    && c.Status == ClaimStatus.ToReview
                    && c.ClaimLines.Count < 10)
                .OrderBy(c => c.CreatedAt)
                .FirstOrDefaultAsync();

            if (claim is null)
            {
                claim = new Claim
                {
                    PatientId = patientId,
                    EncryptedPolicyNumber = encryptionService.Encrypt(policyNumber, _purpose)
                };

                _context.Claims.Add(claim);
            }

            claim.ClaimLines.Add(new ClaimLine { AppointmentId = appointmentId, SubmittedAmount = amount });

            claim.LastModifiedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return claim;
        }

        /// <inheritdoc />
        public async Task UpdateStatus(int claimId, int administrationUserId, ClaimStatus status)
        {
            var claim = await this.GetByIdAsync(claimId);

            if (claim is null)
                throw new KeyNotFoundException("De claim die u probeert aan te passen kan niet worden gevonden.");

            if (claim.Status != ClaimStatus.ToReview &&
                claim.Status != ClaimStatus.ReadyToSend)
            {
                throw new InvalidOperationException("Deze claim kan niet meer worden aangepast.");
            }

            if (claim.Status == status)
                throw new InvalidOperationException("De claim heeft deze status al.");

            if (status == ClaimStatus.ReadyToSend)
            {
                claim.ReviewedById = administrationUserId;
            }
            else
            {
                claim.ReviewedById = null;
            }

            claim.Status = status;
            claim.LastModifiedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task UpdateAmount(int claimLineId, decimal amount)
        {
            var claimLine = await GetClaimLine(claimLineId);

            if (claimLine == null)
                throw new KeyNotFoundException(message: "De gezochte claimline bestaat niet.");

            if (claimLine.Claim == null)
                throw new KeyNotFoundException(message: "De bijbehorende claim kon niet worden gevonden");

            if (claimLine.Claim.Status != ClaimStatus.HandledManually &&
                claimLine.Claim.Status != ClaimStatus.ToReview)
            {
                throw new InvalidOperationException(message: "Je mag deze claimline amount niet aanpassen met de huidige status");
            }

            claimLine.SubmittedAmount = amount;
            claimLine.Claim.LastModifiedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
        }
    }
}
