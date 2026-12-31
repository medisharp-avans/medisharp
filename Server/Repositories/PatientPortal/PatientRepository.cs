using Microsoft.EntityFrameworkCore;
using Server.Data;

namespace Server.Repositories.PatientPortal
{
    /// <summary>
    /// Entity Framework Core repository implementation for <see cref="Patient"/> data and .
    /// </summary>
    public class PatientRepository(AppDbContext context) : Repository<Patient>(context), IPatientRepository
    {
        /// <inheritdoc />
        public async Task<Patient?> GetPatientByUserIdAsync(int userId)
        {
            return await _context.Set<Patient>()
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.UserId == userId);
        }

        /// <inheritdoc />
        public async Task<bool> PatientExistsAsync(int patientId, CancellationToken cancellationToken = default)
        {
            return await _context.Set<Patient>()
                .AsNoTracking()
                .AnyAsync(p => p.Id == patientId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<GeneralPractitioner?> GetGeneralPractitionerByUserIdAsync(int userId)
        {
            return await _context.Set<GeneralPractitioner>()
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.UserId == userId);
        }
    }
}