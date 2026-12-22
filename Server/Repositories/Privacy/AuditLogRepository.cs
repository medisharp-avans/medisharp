using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Repositories.Interfaces;

namespace Server.Repositories.Privacy
{
    /// <summary>Adds and searches lines of the audit trail. Has no update or delete on purpose (AC-PRI-02_2).</summary>
    public class AuditLogRepository(AppDbContext context) : IAuditLogRepository
    {
        /// <inheritdoc />
        public async Task AddAsync(AuditLog line)
        {
            context.AuditLogs.Add(line);
            await context.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task<(List<AuditLog> Items, int TotalCount)> SearchAsync(AuditLogQueryDTO query)
        {
            var lines = context.AuditLogs.AsNoTracking();

            if (query.PatientId is not null) lines = lines.Where(a => a.PatientId == query.PatientId);
            if (query.UserId is not null) lines = lines.Where(a => a.UserId == query.UserId);
            if (!string.IsNullOrWhiteSpace(query.Patient))
            {
                var term = query.Patient.Trim();
                var patientIds = context.Patients
                    .Where(p => p.User != null && ((p.User.FirstName + " " + (p.User.NamePrefix == null ? "" : p.User.NamePrefix + " ") + p.User.LastName).Contains(term) || p.User.Email.Contains(term)))
                    .Select(p => (int?)p.Id);
                lines = lines.Where(a => patientIds.Contains(a.PatientId));
            }
            if (!string.IsNullOrWhiteSpace(query.User))
            {
                var term = query.User.Trim();
                var userIds = context.Users
                    .Where(u => (u.FirstName + " " + (u.NamePrefix == null ? "" : u.NamePrefix + " ") + u.LastName).Contains(term) || u.Email.Contains(term))
                    .Select(u => u.Id);
                lines = lines.Where(a => a.UserEmail.Contains(term) || userIds.Contains(a.UserId));
            }
            if (query.Action is not null) lines = lines.Where(a => a.Action == query.Action);
            if (!string.IsNullOrWhiteSpace(query.EntityType)) lines = lines.Where(a => a.EntityType == query.EntityType);
            if (query.From is not null) lines = lines.Where(a => a.Timestamp >= query.From);
            if (query.To is not null) lines = lines.Where(a => a.Timestamp < query.To);

            var totalCount = await lines.CountAsync();
            var items = await lines
                .OrderByDescending(a => a.Timestamp)
                .ThenByDescending(a => a.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync();

            return (items, totalCount);
        }
    }
}
