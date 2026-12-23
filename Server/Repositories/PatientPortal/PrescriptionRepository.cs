using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Repositories.Interfaces;

namespace Server.Repositories.PatientPortal
{
    public class PrescriptionRepository(AppDbContext context) : Repository<Prescription>(context), IPrescriptionRepository
    {
        /// <inheritdoc />
        public async Task<PagedResult<PrescriptionDTO>> GetPageForPatientUserAsync(int userId, PagedQuery query,
            CancellationToken cancellationToken)
        {
            // No date filter on purpose: old prescriptions have to stay visible (AC-PAT-02a_2).
            var prescriptions = _dbSet.AsNoTracking().Where(p => p.Patient.UserId == userId);

            var term = query.Search?.Trim();
            if (!string.IsNullOrEmpty(term))
                prescriptions = prescriptions.Where(p =>
                    p.Medication.Name.Contains(term) ||
                    (p.Specialist.User.FirstName + " " + p.Specialist.User.LastName).Contains(term));

            var page = new PagedResult<PrescriptionDTO>
            {
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = await prescriptions.CountAsync(cancellationToken)
            };

            page.Items = await Sort(prescriptions, query.SortBy, query.SortDescending)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(p => new PrescriptionDTO
                {
                    Id = p.Id,
                    Medication = p.Medication.Name,
                    Dosage = p.Dosage,
                    Frequency = p.Frequency,
                    NumberOfDoses = p.NumberOfDoses,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    Instructions = p.Instructions,
                    SpecialistName = p.Specialist.User.FirstName + " " + p.Specialist.User.LastName
                })
                .ToListAsync(cancellationToken);

            return page;
        }

        /// <summary>
        /// Sorts on the chosen column. Without a known column: newest first (AC-PAT-02a_1).
        /// On a name, the running prescriptions come before the ended ones.
        /// The id is always the last tie-breaker, so paging is stable.
        /// </summary>
        private static IQueryable<Prescription> Sort(IQueryable<Prescription> prescriptions, string? sortBy, bool descending)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var runningFirst = prescriptions.OrderBy(p => p.EndDate == null || p.EndDate >= today ? 0 : 1);

            IOrderedQueryable<Prescription> sorted = sortBy?.ToLowerInvariant() switch
            {
                "medication" => descending
                    ? runningFirst.ThenByDescending(p => p.Medication.Name)
                    : runningFirst.ThenBy(p => p.Medication.Name),
                "specialist" => descending
                    ? runningFirst.ThenByDescending(p => p.Specialist.User.LastName)
                    : runningFirst.ThenBy(p => p.Specialist.User.LastName),
                "startdate" when !descending => prescriptions.OrderBy(p => p.StartDate).ThenBy(p => p.CreatedAt),
                _ => prescriptions.OrderByDescending(p => p.StartDate).ThenByDescending(p => p.CreatedAt)
            };

            return sorted.ThenBy(p => p.Id);
        }
    }
}
