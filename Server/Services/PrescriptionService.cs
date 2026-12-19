using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    public class PrescriptionService(IPrescriptionRepository repository, IAuditService auditService) : IPrescriptionService
    {
        /// <inheritdoc />
        public Task<IReadOnlyList<PrescriptionDTO>> GetOwnAsync(int userId, CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }
    }
}
