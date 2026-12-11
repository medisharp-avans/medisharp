using Server.Models;
using Server.Models.DTO.Requests;

namespace Server.Repositories.InterFaces
{
    public interface IAuditLogRepository
    {
        /// <summary>Saves a new line.</summary>
        Task AddAsync(AuditLog line);

        /// <summary>The lines that match the filters, newest first, and how many there are on all pages together.</summary>
        Task<(List<AuditLog> Items, int TotalCount)> SearchAsync(AuditLogQueryDTO query);
    }
}
