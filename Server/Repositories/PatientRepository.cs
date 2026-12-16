using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;
using Server.Utils;

namespace Server.Repositories
{
    public class PatientRepository(AppDbContext context) : Repository<Patient>(context), IPatientRepository
    {
        private const int MaxPageSize = 10;

        public async Task<Patient?> GetPatientByUserIdAsync(int userId)
        {
            return await context.Set<Patient>()
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.UserId == userId);
        }

        public async Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedAsync(
            int patientId,
            PagedQuery query)
        {
            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

            var baseQuery = context.Set<ResearchResult>()
                .AsNoTracking()
                .Where(r => r.PatientId == patientId);

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                baseQuery = baseQuery.Where(r =>
                    EF.Functions.Like(r.Type, $"%{term}%") ||
                    EF.Functions.Like(r.Value, $"%{term}%") ||
                    EF.Functions.Like(r.Note, $"%{term}%") ||
                    EF.Functions.Like(r.EnteredBy.FirstName, $"%{term}%") ||
                    EF.Functions.Like(r.EnteredBy.LastName, $"%{term}%"));
            }

            var orderedQuery = ApplyOrdering(baseQuery, query.SortBy, query.SortDescending);

            var totalCount = await orderedQuery.CountAsync();

            var items = await orderedQuery
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new ResearchResultOverviewResponseDTO
                {
                    Id = r.Id,
                    Status = r.Status,
                    Type = r.Type,
                    Value = r.Value,
                    Note = r.Note,
                    ReleasedAt = ConvertDateTimeTo.DutchTime(r.ReleasedAt),
                    EnteredByName = (r.EnteredBy.FirstName + " " + r.EnteredBy.LastName).Trim(),
                    Attachments = r.Attachments != null
                        ? r.Attachments
                            .OrderByDescending(a => a.UploadedAt)
                            .Select(a => new ResearchResultAttachmentResponseDTO
                            {
                                Id = a.Id,
                                FileName = a.FileName,
                                ContentType = a.ContentType,
                                SizeInBytes = a.SizeInBytes,
                                UploadedAt = ConvertDateTimeTo.DutchTime(a.UploadedAt)
                            })
                            .ToList()
                        : new List<ResearchResultAttachmentResponseDTO>()
                })
                .ToListAsync();

            return new PagedResult<ResearchResultOverviewResponseDTO>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        private static IOrderedQueryable<ResearchResult> ApplyOrdering(
            IQueryable<ResearchResult> source,
            string? sortBy,
            bool sortDescending)
        {
            return sortBy?.ToLowerInvariant() switch
            {
                "type" => sortDescending
                    ? source.OrderByDescending(r => r.Type).ThenByDescending(r => r.Id)
                    : source.OrderBy(r => r.Type).ThenByDescending(r => r.Id),
                "status" => sortDescending
                    ? source.OrderByDescending(r => r.Status).ThenByDescending(r => r.ReleasedAt)
                    : source.OrderBy(r => r.Status).ThenByDescending(r => r.ReleasedAt),
                "releasedat" => sortDescending
                    ? source.OrderByDescending(r => r.ReleasedAt).ThenByDescending(r => r.Id)
                    : source.OrderBy(r => r.ReleasedAt).ThenBy(r => r.Id),
                _ => sortDescending
                    ? source.OrderBy(r => r.ReleasedAt).ThenBy(r => r.Id)
                    : source.OrderByDescending(r => r.ReleasedAt).ThenByDescending(r => r.Id)
            };
        }
    }
}
