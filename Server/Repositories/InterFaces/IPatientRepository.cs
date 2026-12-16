using Server.Models;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;

namespace Server.Repositories.InterFaces
{
    public interface IPatientRepository : IRepository<Patient>
    {
        Task<Patient?> GetPatientByUserIdAsync(int userId);
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedAsync(int patientId, PagedQuery query);
    }
}
