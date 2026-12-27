
namespace Server.Repositories.Interfaces.Privacy
{
    public interface IAuditLogRepository
    {
        /// <summary>Saves a new line.</summary>
        Task AddAsync(AuditLog line);

        /// <summary>The lines that match the filters and the search, one page sorted as asked (default newest first), and how many there are on all pages together.</summary>
        Task<(List<AuditLog> Items, int TotalCount)> SearchAsync(AuditLogQueryDTO query);
    }
}
