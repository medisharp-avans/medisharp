using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Repositories.InterFaces;

using Server.Models.DTO.Responses;

namespace Server.Repositories
{
    public class TreatmentCodeRepository : Repository<TreatmentCode>, ITreatmentCodeRepository
    {
        public TreatmentCodeRepository(AppDbContext context)
            : base(context)
        {
        }

        public async Task<TreatmentCode?> GetByCodeAsync(string code)
        {
            return await _context.TreatmentCodes.FirstOrDefaultAsync(t => t.Code == code);
        }

        public Task<TreatmentCode?> FindByCodeAsync(string code, CancellationToken cancellationToken) =>
            _context.TreatmentCodes.AsNoTracking().SingleOrDefaultAsync(treatment => treatment.Code == code, cancellationToken);

        public async Task<IReadOnlyList<string>> GetSpecialismsAsync(CancellationToken cancellationToken) =>
            await _context.TreatmentCodes.Select(treatment => treatment.Specialism).Distinct()
                .OrderBy(specialism => specialism).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<TreatmentCodeDTO>> GetBySpecialismAsync(
            string specialism, CancellationToken cancellationToken) =>
            await _context.TreatmentCodes.Where(treatment => treatment.Specialism == specialism)
                .OrderBy(treatment => treatment.Description).ThenBy(treatment => treatment.Code)
                .Select(treatment => new TreatmentCodeDTO(treatment.Code, treatment.Description, treatment.DurationInQuarters))
                .ToListAsync(cancellationToken);
    }
}
