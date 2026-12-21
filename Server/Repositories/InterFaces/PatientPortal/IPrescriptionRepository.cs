
namespace Server.Repositories.InterFaces.PatientPortal
{
    public interface IPrescriptionRepository : IRepository<Prescription>
    {
        /// <summary>All prescriptions of the patient with this user account, newest first.</summary>
        Task<IReadOnlyList<PrescriptionDTO>> GetForPatientUserAsync(int userId, CancellationToken cancellationToken);
    }
}
