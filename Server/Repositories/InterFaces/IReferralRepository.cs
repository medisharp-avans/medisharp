using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;

namespace Server.Repositories.InterFaces
{
    public interface IReferralRepository : IRepository<Referral>
    {
        Task<int?> FindGeneralPractitionerIdAsync(int userId, CancellationToken cancellationToken);
        Task<bool> IsSpecialistInSpecialismAsync(int specialistId, Specialism specialism,
            CancellationToken cancellationToken);
        Task AddIntakeAsync(Patient submittedPatient, Referral referral, CancellationToken cancellationToken);
        Task<ReferralPatientSearchDTO> FindPatientsByNameAsync(string name, int gpUserId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ReferralListItemDTO>> GetOpenPageAsync(
            int page, int? ownerUserId, CancellationToken cancellationToken);
        Task<ReferralOptionsDTO> GetOptionsAsync(CancellationToken cancellationToken);
    }
}
