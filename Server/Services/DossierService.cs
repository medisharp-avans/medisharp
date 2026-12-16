using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    public class DossierService(IPatientRepository repository) : IDossierService
    {
        public async Task<ResearchResultOverviewResponseDTO> GetResearchResultPatient(PagedQuery query, int userId)
        {
            return new ResearchResultOverviewResponseDTO();
        }
    }
}
