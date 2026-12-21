using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services.PatientPortal
{
    public class PrescriptionService(IPrescriptionRepository repository, IAuditService auditService) : IPrescriptionService
    {
        /// <inheritdoc />
        public Task<PagedResult<PrescriptionDTO>> GetOwnAsync(int userId, PagedQuery query, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }
}
