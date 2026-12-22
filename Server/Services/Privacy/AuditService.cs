using System.Globalization;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services.Privacy
{
    /// <inheritdoc />
    public class AuditService(IAuditLogRepository repository, ICurrentUserService currentUserService, TimeProvider clock)
        : IAuditService
    {
        /// <inheritdoc />
        public async Task LogViewAsync(string entityType, string? entityId = null, int? patientId = null, string? details = null)
        {
            var user = currentUserService.Get()
                ?? throw new InvalidOperationException("Inzien kan niet worden vastgelegd zonder ingelogde gebruiker.");

            await repository.AddAsync(new AuditLog
            {
                Timestamp = clock.GetUtcNow().UtcDateTime,
                UserId = user.UserId,
                UserEmail = user.Email,
                UserRole = user.Role,
                Action = AuditAction.Inzien,
                EntityType = entityType,
                EntityId = entityId,
                PatientId = patientId,
                Details = details,
            });
        }

        /// <inheritdoc />
        public async Task<PagedResult<AuditLogResponseDTO>> GetLogsAsync(AuditLogQueryDTO query)
        {
            query.From = ToUtc(query.From);
            query.To = ToUtc(query.To);

            await LogViewAsync(nameof(AuditLog), patientId: query.PatientId, details: DescribeFilters(query));

            var (items, totalCount) = await repository.SearchAsync(query);
            return new PagedResult<AuditLogResponseDTO>
            {
                Items = items.Select(ToDto).ToList(),
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        /// <summary>
        /// A moment in UTC. Model binding turns a date with 'Z' into local time; a moment without time zone is taken as UTC.
        /// </summary>
        private static DateTime? ToUtc(DateTime? moment) => moment?.Kind switch
        {
            null => null,
            DateTimeKind.Unspecified => DateTime.SpecifyKind(moment.Value, DateTimeKind.Utc),
            _ => moment.Value.ToUniversalTime(),
        };

        // SQL Server does not store the time zone; marked as UTC the JSON ends with 'Z', so the browser shows local time
        private static AuditLogResponseDTO ToDto(AuditLog line) => new(
            line.Id, DateTime.SpecifyKind(line.Timestamp, DateTimeKind.Utc), line.UserId, line.UserEmail, line.UserRole.ToString(), line.Action.ToString(),
            line.EntityType, line.EntityId, line.PatientId, line.Details);

        /// <summary>The filters used, for example <c>Filters: patiënt 3, actie Wijzigen</c>, so the log shows what was searched.</summary>
        private static string DescribeFilters(AuditLogQueryDTO query)
        {
            var filters = new List<string>();
            if (query.PatientId is not null) filters.Add($"patiënt {query.PatientId}");
            if (!string.IsNullOrWhiteSpace(query.Search)) filters.Add($"zoekterm '{query.Search.Trim()}'");
            if (!string.IsNullOrWhiteSpace(query.Patient)) filters.Add($"patiënt '{query.Patient.Trim()}'");
            if (query.UserId is not null) filters.Add($"gebruiker {query.UserId}");
            if (!string.IsNullOrWhiteSpace(query.User)) filters.Add($"gebruiker '{query.User.Trim()}'");
            if (query.Action is not null) filters.Add($"actie {query.Action}");
            if (!string.IsNullOrWhiteSpace(query.EntityType)) filters.Add($"gegeven {query.EntityType}");
            if (query.From is not null) filters.Add($"vanaf {query.From.Value.ToString("u", CultureInfo.InvariantCulture)}");
            if (query.To is not null) filters.Add($"tot {query.To.Value.ToString("u", CultureInfo.InvariantCulture)}");

            var description = filters.Count == 0 ? "Audit trail bekeken zonder filters" : "Filters: " + string.Join(", ", filters);
            return $"{description} (pagina {query.Page})";
        }
    }
}
