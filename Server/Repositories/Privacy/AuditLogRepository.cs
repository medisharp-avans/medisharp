using System.Linq.Expressions;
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
                var userIds = UserIdsMatching(term);
                lines = lines.Where(a => a.UserEmail.Contains(term) || userIds.Contains(a.UserId));
            }
            if (query.Action is not null) lines = lines.Where(a => a.Action == query.Action);
            if (!string.IsNullOrWhiteSpace(query.EntityType)) lines = lines.Where(a => a.EntityType == query.EntityType);
            if (query.From is not null) lines = lines.Where(a => a.Timestamp >= query.From);
            if (query.To is not null) lines = lines.Where(a => a.Timestamp < query.To);

            lines = ApplySearch(lines, query.Search);

            var totalCount = await lines.CountAsync();
            var items = await ApplySort(lines, query.SortBy, query.SortDescending)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        /// <summary>The ids of the users whose name or email address contains the text (also users who are no longer on a line).</summary>
        private IQueryable<int> UserIdsMatching(string term) =>
            context.Users
                .Where(u => (u.FirstName + " " + (u.NamePrefix == null ? "" : u.NamePrefix + " ") + u.LastName).Contains(term) || u.Email.Contains(term))
                .Select(u => u.Id);

        /// <summary>Free text: the user (name or email address), the kind or key of the data, or the details.</summary>
        private IQueryable<AuditLog> ApplySearch(IQueryable<AuditLog> lines, string? search)
        {
            if (string.IsNullOrWhiteSpace(search)) return lines;

            var term = search.Trim();
            var userIds = UserIdsMatching(term);
            return lines.Where(a =>
                a.UserEmail.Contains(term) ||
                userIds.Contains(a.UserId) ||
                a.EntityType.Contains(term) ||
                a.EntityId == term ||
                // Not the lines of the audit trail itself: the search is logged before it runs and would always find itself
                (a.Details != null && a.EntityType != nameof(AuditLog) && a.Details.Contains(term)));
        }

        /// <summary>
        /// Sorts on the chosen column (case-insensitive). Without a known column: newest first.
        /// The id is always the last tie-breaker, so paging is stable.
        /// </summary>
        private static IQueryable<AuditLog> ApplySort(IQueryable<AuditLog> lines, string? sortBy, bool descending)
        {
            IOrderedQueryable<AuditLog> sorted = sortBy?.ToLowerInvariant() switch
            {
                "timestamp" => Order(lines, a => a.Timestamp, descending),
                "user" => Order(lines, a => a.UserEmail, descending),
                "role" => Order(lines, a => a.UserRole, descending),
                "action" => Order(lines, a => a.Action, descending),
                "entity" => Order(lines, a => a.EntityType, descending),
                "patient" => Order(lines, a => a.PatientId, descending),
                _ => lines.OrderByDescending(a => a.Timestamp)
            };
            return sorted.ThenByDescending(a => a.Id);
        }

        private static IOrderedQueryable<AuditLog> Order<TKey>(
            IQueryable<AuditLog> lines,
            Expression<Func<AuditLog, TKey>> key,
            bool descending) =>
            descending ? lines.OrderByDescending(key) : lines.OrderBy(key);
    }
}
