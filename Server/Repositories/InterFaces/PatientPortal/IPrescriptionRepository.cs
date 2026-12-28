
namespace Server.Repositories.Interfaces.PatientPortal
{
    public interface IPrescriptionRepository : IRepository<Prescription>
    {
        /// <summary>
        /// One page of the prescriptions of the patient with this user account. Without a sort column: newest first.
        /// Search looks in the medication and the name of the specialist; sort on "status", "medication", "dosage",
        /// "frequency", "numberofdoses", "startdate" or "specialist". With a <paramref name="status"/> only the running
        /// or only the ended prescriptions.
        /// </summary>
        Task<PagedResult<PrescriptionDTO>> GetPageForPatientUserAsync(int userId, PagedQuery query, PrescriptionStatus? status,
            CancellationToken cancellationToken);
    }
}
