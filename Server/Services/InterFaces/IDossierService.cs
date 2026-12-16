using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces
{
    public interface IDossierService
    {
        Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultPatient(PagedQuery query, int userId);
    }
}