using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;

namespace Server.Services.InterFaces;

/// <summary>Provides the referral workflow and the reference data for the form.</summary>
public interface IReferralIntakeService
{
    Task<CreateReferralResult> CreateAsync(CreateReferralIntakeDTO request, int userId,
        CancellationToken cancellationToken = default);
    Task<CreateReferralResult> CreateWithAttachmentsAsync(CreateReferralIntakeDTO request, int userId,
        IReadOnlyList<IFormFile> files, CancellationToken cancellationToken);
    Task<ReferralPatientSearchDTO> FindPatientsByNameAsync(string query, int userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReferralListItemDTO>> GetOpenReferralsAsync(
        int page, int? ownerUserId, CancellationToken cancellationToken);
    Task<ReferralOptionsDTO> GetOptionsAsync(CancellationToken cancellationToken);

    /// <summary>Gets specialist IDs and display names for the referral form's selected specialism.</summary>
    Task<IReadOnlyList<SpecialistOptionDTO>> GetSpecialistOptionsAsync(
        Specialism specialism, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetSpecialismsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<TreatmentCodeDTO>> GetTreatmentsAsync(string specialism, CancellationToken cancellationToken);
}
