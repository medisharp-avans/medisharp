
namespace Server.Repositories.Interfaces.PatientPortal
{
    public interface IPrescriptionRepository : IRepository<Prescription>
    {
        /// <summary>
        /// One page of the prescriptions of the patient with this user account. Without a sort column: newest first.
        /// Search looks in the medication and the name of the specialist; sort on "medication", "startdate" or "specialist".
        /// </summary>
        Task<PagedResult<PrescriptionDTO>> GetPageForPatientUserAsync(int userId, PagedQuery query, CancellationToken cancellationToken);
    }
}
