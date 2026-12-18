using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    public class DossierService(IPatientRepository repository) : IDossierService
    {
        /// <inheritdoc />
        public async Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultPatient(
            PagedQuery query,
            int userId)
        {
            var patient = await repository.GetPatientByUserIdAsync(userId);

            if (patient == null)
                throw new KeyNotFoundException($"Geen patiënt gevonden voor gebruiker {userId}.");

            return await repository.GetResearchResultsPagedAsync(patient.Id, query);
        }
    }
}