using Server.Repositories.Interfaces;
using Server.Services.Interfaces;

namespace Server.Services.PatientPortal
{
    public class PrescriptionService(IPrescriptionRepository repository, IAuditService auditService) : IPrescriptionService
    {
        /// <inheritdoc />
        public async Task<PagedResult<PrescriptionDTO>> GetOwnAsync(int userId, PagedQuery query,
            PrescriptionStatus? status, CancellationToken cancellationToken)
        {
            var page = await repository.GetPageForPatientUserAsync(userId, query, status, cancellationToken);

            // Medical data, so viewing it goes in the audit trail (PRI-02)
            await auditService.LogViewAsync(nameof(Prescription),
                details: $"Eigen voorschrijvingen (pagina {page.Page}, {page.Items.Count} van {page.TotalCount})");

            return page;
        }
    }
}
