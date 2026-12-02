using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;

namespace Server.Repositories.InterFaces
{
    public interface IReferralRepository : IRepository<Referral>
    {
        Task<Referral> CreateAsync(CreateReferralRequestDTO dto);
        Task<int?> FindGeneralPractitionerIdAsync(int userId, CancellationToken cancellationToken);
        Task AddIntakeAsync(Patient submittedPatient, Referral referral, CancellationToken cancellationToken);
        Task<IReadOnlyList<ReferralPatientDTO>> FindPatientsByLastNameAsync(
            string lastName, int offset, CancellationToken cancellationToken);
        Task<IReadOnlyList<ReferralListItemDTO>> GetOpenPageAsync(
            int page, int? ownerUserId, CancellationToken cancellationToken);
        Task<ReferralOptionsDTO> GetOptionsAsync(CancellationToken cancellationToken);
    }
}
