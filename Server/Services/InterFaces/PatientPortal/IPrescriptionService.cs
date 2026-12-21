
namespace Server.Services.InterFaces.PatientPortal
{
    public interface IPrescriptionService
    {
        /// <summary>The prescriptions of the logged in patient, newest first (PAT-02a).</summary>
        Task<IReadOnlyList<PrescriptionDTO>> GetOwnAsync(int userId, CancellationToken cancellationToken);
    }
}
