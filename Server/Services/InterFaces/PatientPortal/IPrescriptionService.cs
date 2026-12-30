
namespace Server.Services.Interfaces.PatientPortal
{
    public interface IPrescriptionService
    {
        /// <summary>
        /// One page of the prescriptions of the logged in patient, running ones first and then newest first by default (PAT-02a).
        /// With a <paramref name="status"/> only the running or only the ended ones.
        /// </summary>
        Task<PagedResult<PrescriptionDTO>> GetOwnAsync(int userId, PagedQuery query, PrescriptionStatus? status,
            CancellationToken cancellationToken);
    }
}
