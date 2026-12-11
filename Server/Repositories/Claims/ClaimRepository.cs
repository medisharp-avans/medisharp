using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Models.Claims;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.DTO.Responses.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Repositories.InterFaces;
using Server.Repositories.InterFaces.Claims;

namespace Server.Repositories.Claims
{
    public class ClaimRepository(AppDbContext context) : Repository<Claim>(context), IClaimRepository
    {
        /// <inheritdoc />
        public async Task<(List<ClaimOverviewDTO> Items, int TotalCount)> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null)
        {
            var claims = _context.Claims.AsNoTracking();
            if (status is { } wanted) claims = claims.Where(c => c.Status == wanted);

            var rows = ApplySearch(ToOverview(claims), query.Search);

            var totalCount = await rows.CountAsync();
            var items = await ApplySort(rows, query.SortBy, query.SortDescending)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        /// <inheritdoc />
        public Task<int> CountToReviewAsync() =>
            _context.Claims.CountAsync(c => c.Status == ClaimStatus.ToReview);

        /// <inheritdoc />
        public Task<List<Claim>> GetForSubmissionAsync(IReadOnlyCollection<int> claimIds) =>
            _context.Claims
                .Include(c => c.ClaimLines)
                    .ThenInclude(l => l.Appointment)
                        .ThenInclude(a => a.Referral!)
                            .ThenInclude(r => r.TreatmentCodeDetails)
                .Where(c => claimIds.Contains(c.Id))
                .AsSplitQuery()
                .ToListAsync();

        /// <inheritdoc />
        public Task<AdministrationEmployee?> GetAdministrationEmployeeByUserIdAsync(int userId) =>
            _context.AdministrationEmployee.SingleOrDefaultAsync(e => e.UserId == userId);

        /// <inheritdoc />
        public Task<List<ClaimLine>> GetLinesAwaitingInsurerAsync() =>
            _context.ClaimLines
                .Include(l => l.Appointment)
                    .ThenInclude(a => a.Referral)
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
                    : c.Patient.User == null ? "" : c.Patient.User.FirstName + " " + c.Patient.User.LastName,
                PolicyNumber = c.PolicyNumber,
                Status = c.Status,
                LineCount = c.ClaimLines.Count,
                TotalAmount = c.ClaimLines.Sum(l => l.SubmittedAmount),
                ReviewedByName = c.ReviewedBy != null ? c.ReviewedBy.User.FirstName + " " + c.ReviewedBy.User.LastName : null,
                CreatedAt = c.CreatedAt,
                SubmittedAt = c.SubmittedAt,
                LastModifiedAt = c.LastModifiedAt,
                IsSubmitted = c.BatchId != null || c.SubmittedAt != null,
                // A referral always has a treatment code, so a line without a referral is a line without a code.
                HasTreatmentWithoutCode = c.ClaimLines.Any(l => l.Appointment.Referral == null)
            });

        /// <summary>Keeps the rows whose claim number, patient, policy number or reviewer matches the search term.</summary>
        private static IQueryable<ClaimOverviewDTO> ApplySearch(IQueryable<ClaimOverviewDTO> rows, string? search)
        {
            var term = search?.Trim().TrimStart('#');
            if (string.IsNullOrEmpty(term)) return rows;

            var isNumber = int.TryParse(term, out var claimId);

            return rows.Where(r =>
                (isNumber && r.Id == claimId) ||
                r.PatientName.Contains(term) ||
                r.PolicyNumber.Contains(term) ||
                (r.ReviewedByName != null && r.ReviewedByName.Contains(term)));
        }

        /// <summary>
        /// Sorts on the chosen column (case-insensitive). Without a known column: claims to review first,
        /// then the most recently changed. The claim number is always the last tie-breaker, so paging is stable.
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
                "linecount" => Order(rows, r => r.LineCount, descending),
                "totalamount" => Order(rows, r => r.TotalAmount, descending),
                "reviewedby" => Order(rows, r => r.ReviewedByName, descending),
                "createdat" => Order(rows, r => r.CreatedAt, descending),
                // Claims that were never submitted have no date; keep them at the bottom in both directions.
                "submittedat" => descending
                    ? rows.OrderBy(r => r.SubmittedAt == null).ThenByDescending(r => r.SubmittedAt)
                    : rows.OrderBy(r => r.SubmittedAt == null).ThenBy(r => r.SubmittedAt),
                "lastmodifiedat" => Order(rows, r => r.LastModifiedAt, descending),
                _ => rows
                    .OrderBy(r => r.Status == ClaimStatus.ToReview ? 0 : 1)
                    .ThenByDescending(r => r.LastModifiedAt)
            };

            return sorted.ThenBy(r => r.Id);
        }

        private static IOrderedQueryable<ClaimOverviewDTO> Order<TKey>(
            IQueryable<ClaimOverviewDTO> rows,
            Expression<Func<ClaimOverviewDTO, TKey>> key,
            bool descending) =>
            descending ? rows.OrderByDescending(key) : rows.OrderBy(key);
    }
}
