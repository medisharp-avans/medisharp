using Server.Models;

using Server.Models.DTO.Responses;

namespace Server.Repositories.InterFaces
{
    public interface ITreatmentCodeRepository : IRepository<TreatmentCode>
    {
        Task<TreatmentCode?> GetByCodeAsync(string code);
        Task<TreatmentCode?> FindByCodeAsync(string code, CancellationToken cancellationToken);
        Task<IReadOnlyList<string>> GetSpecialismsAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<TreatmentCodeDTO>> GetBySpecialismAsync(string specialism, CancellationToken cancellationToken);
    }
}
