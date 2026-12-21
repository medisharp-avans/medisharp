
namespace Server.Services.InterFaces.PatientPortal
{
    public interface IPrescriptionService
    {
        /// <summary>One page of the prescriptions of the logged in patient, newest first by default (PAT-02a).</summary>
        Task<PagedResult<PrescriptionDTO>> GetOwnAsync(int userId, PagedQuery query, CancellationToken cancellationToken);
    }
}
