using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces
{
    public interface IDossierService
    {
        Task<ResearchResultOverviewResponseDTO> GetResearchResultPatient(int userId);
    }
}
