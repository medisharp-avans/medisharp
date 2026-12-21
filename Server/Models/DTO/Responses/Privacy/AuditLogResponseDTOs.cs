namespace Server.Models.DTO.Responses.Privacy
{
    /// <summary>One line of the audit trail.</summary>
    /// <param name="Id">Id of the line.</param>
    /// <param name="Timestamp">Moment of the action (UTC).</param>
    /// <param name="UserId">Id of the user who did it.</param>
    /// <param name="UserEmail">Email address of that user at that moment.</param>
    /// <param name="UserRole">Role of that user at that moment.</param>
    /// <param name="Action">Inzien, Toevoegen, Wijzigen or Verwijderen.</param>
    /// <param name="EntityType">Kind of data, for example <c>Patient</c>.</param>
    /// <param name="EntityId">Key of the record, or <c>null</c> for a list.</param>
    /// <param name="PatientId">The patient the data belongs to, or <c>null</c>.</param>
    /// <param name="Details">Extra context, such as the names of changed fields.</param>
    public record AuditLogResponseDTO(
        long Id,
        DateTime Timestamp,
        int UserId,
        string UserEmail,
        string UserRole,
        string Action,
        string EntityType,
        string? EntityId,
        int? PatientId,
        string? Details);

    /// <summary>One page of audit trail lines, newest first.</summary>
    /// <param name="Items">The lines on this page.</param>
    /// <param name="Page">Page number, starting at 1.</param>
    /// <param name="PageSize">Lines per page.</param>
    /// <param name="TotalCount">Number of lines that match the filters, on all pages together.</param>
    public record AuditLogPageResponseDTO(List<AuditLogResponseDTO> Items, int Page, int PageSize, int TotalCount);
}
