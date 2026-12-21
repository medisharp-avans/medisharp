using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Repositories.InterFaces;

namespace Server.Repositories.PatientPortal
{
    public class PrescriptionRepository(AppDbContext context) : Repository<Prescription>(context), IPrescriptionRepository
    {
        /// <inheritdoc />
        public Task<PagedResult<PrescriptionDTO>> GetPageForPatientUserAsync(int userId, PagedQuery query,
            CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }
}
