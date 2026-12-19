using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class PrescriptionRepository(AppDbContext context) : Repository<Prescription>(context), IPrescriptionRepository
    {
        /// <inheritdoc />
        public async Task<IReadOnlyList<PrescriptionDTO>> GetForPatientUserAsync(int userId, CancellationToken cancellationToken)
        {
            // No date filter on purpose: old prescriptions have to stay visible (AC-PAT-02a_2).
            return await _dbSet
                .AsNoTracking()
                .Where(p => p.Patient.UserId == userId)
                .OrderByDescending(p => p.StartDate)
                .ThenByDescending(p => p.CreatedAt)
                .Select(p => new PrescriptionDTO
                {
                    Id = p.Id,
                    Medication = p.Medication,
                    Dosage = p.Dosage,
                    Frequency = p.Frequency,
                    NumberOfDoses = p.NumberOfDoses,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    Instructions = p.Instructions,
                    SpecialistName = p.Specialist.User.FirstName + " " + p.Specialist.User.LastName
                })
                .ToListAsync(cancellationToken);
        }
    }
}
