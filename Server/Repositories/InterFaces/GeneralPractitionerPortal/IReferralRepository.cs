namespace Server.Repositories.Interfaces.GeneralPractitionerPortal
{
    public interface IReferralRepository : IRepository<Referral>
    {
        Task<int?> FindGeneralPractitionerIdAsync(int userId, CancellationToken cancellationToken);
        Task<bool> IsSpecialistInSpecialismAsync(int specialistId, Specialism specialism,
            CancellationToken cancellationToken);
        Task AddIntakeAsync(Patient submittedPatient, Referral referral, CancellationToken cancellationToken);
        Task<ReferralPatientSearchDTO> FindPatientsByNameAsync(string name, int gpUserId, CancellationToken cancellationToken);
        Task<(IReadOnlyList<ReferralListItemDTO> Items, int TotalCount)> GetOpenPageAsync(
            PagedQuery query, ReferralUrgency? urgency, int? ownerUserId, CancellationToken cancellationToken);
        Task<ReferralOptionsDTO> GetOptionsAsync(CancellationToken cancellationToken);

    /// <summary>True when another patient (with a different BSN) already uses this contact email.</summary>
    Task<bool> IsEmailOfOtherPatientAsync(string email, string bsn, CancellationToken cancellationToken);
    }
}
