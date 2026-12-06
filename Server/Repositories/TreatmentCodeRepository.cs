using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Models.Enums;
using Server.Repositories.InterFaces;

using Server.Models.DTO.Responses;

namespace Server.Repositories
{
    public class TreatmentCodeRepository(AppDbContext context) : Repository<TreatmentCode>(context), ITreatmentCodeRepository
    {
        /// <inheritdoc />
        public async Task<TreatmentCode?> GetByCodeAsync(string code)
        {
            return await _context.TreatmentCodes.FirstOrDefaultAsync(t => t.Code == code);
        }

        public Task<TreatmentCode?> FindByCodeAsync(string code, CancellationToken cancellationToken) =>
            _context.TreatmentCodes.AsNoTracking().SingleOrDefaultAsync(treatment => treatment.Code == code && treatment.IsActive, cancellationToken);

        public async Task<IReadOnlyList<string>> GetSpecialismsAsync(CancellationToken cancellationToken) =>
            (await _context.TreatmentCodes.Where(treatment => treatment.IsActive)
                .Select(treatment => treatment.Specialism).Distinct().ToListAsync(cancellationToken))
                .Select(specialism => specialism.ToString()).OrderBy(specialism => specialism).ToList();

        public async Task<IReadOnlyList<TreatmentCodeDTO>> GetBySpecialismAsync(
            string specialism, CancellationToken cancellationToken)
        {
            if (!Enum.TryParse<Specialism>(specialism, true, out var parsed) || !Enum.IsDefined(parsed)) return [];

            return await _context.TreatmentCodes.Where(treatment => treatment.IsActive && treatment.Specialism == parsed)
                .OrderBy(treatment => treatment.Description).ThenBy(treatment => treatment.Code)
                .Select(treatment => new TreatmentCodeDTO(treatment.Code, treatment.Description, treatment.DurationInQuarters))
                .ToListAsync(cancellationToken);
        }
    }
}
