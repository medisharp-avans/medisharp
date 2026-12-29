using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Repositories.Interfaces;

namespace Server.Repositories.PatientPortal
{
    public class PrescriptionRepository(AppDbContext context) : Repository<Prescription>(context), IPrescriptionRepository
    {
        /// <inheritdoc />
        public async Task<PagedResult<PrescriptionDTO>> GetPageForPatientUserAsync(int userId, PagedQuery query,
            PrescriptionStatus? status, CancellationToken cancellationToken)
        {
            // No date filter on purpose: old prescriptions have to stay visible (AC-PAT-02a_2).
            var prescriptions = _dbSet.AsNoTracking().Where(p => p.Patient.UserId == userId);

            var today = DateOnly.FromDateTime(DateTime.Today);
            if (status == PrescriptionStatus.Running)
                prescriptions = prescriptions.Where(p => p.EndDate == null || p.EndDate >= today);
            else if (status == PrescriptionStatus.Ended)
                prescriptions = prescriptions.Where(p => p.EndDate != null && p.EndDate < today);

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
        /// Running prescriptions always come before ended ones, then it sorts on the chosen column.
        /// Without a known column: newest first (AC-PAT-02a_1).
        /// The id is always the last tie-breaker, so paging is stable.
        /// </summary>
        private static IQueryable<Prescription> Sort(IQueryable<Prescription> prescriptions, string? sortBy, bool descending)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var runningFirst = prescriptions.OrderBy(p => p.EndDate == null || p.EndDate >= today ? 0 : 1);

            IOrderedQueryable<Prescription> sorted = sortBy?.ToLowerInvariant() switch
            {
                // Sorting on the status itself: running ones first (or last when descending), then the newest.
                "status" => descending
                    ? prescriptions.OrderByDescending(p => p.EndDate == null || p.EndDate >= today ? 0 : 1)
                        .ThenByDescending(p => p.StartDate).ThenByDescending(p => p.CreatedAt)
                    : runningFirst.ThenByDescending(p => p.StartDate).ThenByDescending(p => p.CreatedAt),
                "medication" => descending
                    ? runningFirst.ThenByDescending(p => p.Medication.Name)
                    : runningFirst.ThenBy(p => p.Medication.Name),
                "dosage" => descending
                    ? runningFirst.ThenByDescending(p => p.Dosage)
                    : runningFirst.ThenBy(p => p.Dosage),
                "frequency" => descending
                    ? runningFirst.ThenByDescending(p => p.Frequency)
                    : runningFirst.ThenBy(p => p.Frequency),
                "numberofdoses" => descending
                    ? runningFirst.ThenByDescending(p => p.NumberOfDoses)
                    : runningFirst.ThenBy(p => p.NumberOfDoses),
                "specialist" => descending
                    ? runningFirst.ThenByDescending(p => p.Specialist.User.LastName)
                    : runningFirst.ThenBy(p => p.Specialist.User.LastName),
                "startdate" when !descending => runningFirst.ThenBy(p => p.StartDate).ThenBy(p => p.CreatedAt),
                _ => runningFirst.ThenByDescending(p => p.StartDate).ThenByDescending(p => p.CreatedAt)
            };

            return sorted.ThenBy(p => p.Id);
        }
    }
}
