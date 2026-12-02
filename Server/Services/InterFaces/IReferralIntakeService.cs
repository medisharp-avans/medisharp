using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces;

/// <summary>Provides the referral workflow and the reference data for the form.</summary>
public interface IReferralIntakeService
{
    Task<CreateReferralResult> CreateAsync(CreateReferralIntakeDTO request, int userId,
        CancellationToken cancellationToken = default);
    Task<CreateReferralResult> CreateWithAttachmentsAsync(CreateReferralIntakeDTO request, int userId,
        IReadOnlyList<IFormFile> files, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReferralPatientDTO>> FindPatientsByLastNameAsync(
        string lastName, int offset, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReferralListItemDTO>> GetOpenReferralsAsync(
        int page, int? ownerUserId, CancellationToken cancellationToken);
    Task<ReferralOptionsDTO> GetOptionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetSpecialismsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<TreatmentCodeDTO>> GetTreatmentsAsync(string specialism, CancellationToken cancellationToken);
}
