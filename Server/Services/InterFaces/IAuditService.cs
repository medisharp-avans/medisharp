using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces
{
    /// <summary>
    /// The audit trail (PRI-02). Adding, changing and deleting is logged automatically when it is saved
    /// (see <c>AuditSaveChangesInterceptor</c>). Viewing is not: a service that returns patient data
    /// calls <see cref="LogViewAsync"/> itself.
    /// </summary>
    public interface IAuditService
    {
        /// <summary>Logs that the logged in user viewed data (AC-PRI-02_1).</summary>
        /// <param name="entityType">Kind of data, for example <c>nameof(Patient)</c>.</param>
        /// <param name="entityId">Key of the record, or <c>null</c> for a list.</param>
        /// <param name="patientId">The patient the data belongs to, or <c>null</c>.</param>
        /// <param name="details">Extra context, without medical data.</param>
        /// <exception cref="InvalidOperationException">There is no logged in user, so the view cannot be attributed to anyone.</exception>
        Task LogViewAsync(string entityType, string? entityId = null, int? patientId = null, string? details = null);

        /// <summary>
        /// Searches the audit trail and logs that the logged in user viewed it (AC-PRI-02_3).
        /// The view is logged first, so it appears in the result and no lines are shown without a log.
        /// </summary>
        Task<AuditLogPageResponseDTO> GetLogsAsync(AuditLogQueryDTO query);
    }
}
