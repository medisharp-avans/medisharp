using Server.Models;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    public class PrescriptionService(IPrescriptionRepository repository, IAuditService auditService) : IPrescriptionService
    {
        /// <inheritdoc />
        public async Task<IReadOnlyList<PrescriptionDTO>> GetOwnAsync(int userId, CancellationToken cancellationToken)
        {
            var prescriptions = await repository.GetForPatientUserAsync(userId, cancellationToken);

            // Medical data, so viewing it goes in the audit trail (PRI-02)
            await auditService.LogViewAsync(nameof(Prescription), details: $"Eigen voorschrijvingen ({prescriptions.Count})");

            return prescriptions;
        }
    }
}
