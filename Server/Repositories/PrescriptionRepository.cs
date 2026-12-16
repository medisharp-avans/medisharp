using Server.Data;
using Server.Models;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class PrescriptionRepository(AppDbContext context) : Repository<Prescription>(context), IPrescriptionRepository
    {
        /// <inheritdoc />
        public Task<IReadOnlyList<PrescriptionDTO>> GetForPatientUserAsync(int userId, CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<PrescriptionDTO>>([]);
        }
    }
}
