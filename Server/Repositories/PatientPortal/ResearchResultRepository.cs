using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models.DTO.Responses;

namespace Server.Repositories.PatientPortal
{
    /// <summary>
    /// Entity Framework Core repository implementation for <see cref="ResearchResult"/> entities and their attachments.
    /// </summary>
    public class ResearchResultRepository(AppDbContext context) : Repository<ResearchResult>(context), IResearchResultRepository
    {
        /// <inheritdoc />
        public async Task<ResearchResultOverviewResponseDTO?> GetResearchResultByIdForSpecialistAsync(
            int researchResultId,
            int specialistUserId,
            CancellationToken cancellationToken = default)
        {
            var entity = await _context.Set<ResearchResult>()
                .AsNoTracking()
                .Include(r => r.EnteredBy)
                .Include(r => r.Attachments)
                .Include(r => r.Patient!)
                    .ThenInclude(p => p.User)
                .FirstOrDefaultAsync(
                    r => r.Id == researchResultId && r.EnteredById == specialistUserId,
                    cancellationToken);

            return entity is null ? null : MapToOverviewResponse(entity, includePatientInfo: true);
        }

        /// <inheritdoc />
        public Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedForPatientAsync(
            int patientId,
            PagedQuery query,
            ResearchResultStatus? status = null)
        {
            var scopedQuery = _context.Set<ResearchResult>()
                .AsNoTracking()
                .Where(r => r.PatientId == patientId &&
                            r.Status != ResearchResultStatus.Concept);

            return BuildPagedResearchResultsAsync(scopedQuery, query, status);
        }

        /// <inheritdoc />
        public Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedForGeneralPractitionerAsync(
            int generalPractitionerId,
            PagedQuery query,
            ResearchResultStatus? status = null)
        {
            var scopedQuery = _context.Set<ResearchResult>()
                .AsNoTracking()
                .Where(r => r.Patient != null && r.Patient.GeneralPractitionerId == generalPractitionerId);

            return BuildPagedResearchResultsAsync(scopedQuery, query, status, includePatientInfo: true);
        }

        /// <inheritdoc />
        public Task<PagedResult<ResearchResultOverviewResponseDTO>> GetResearchResultsPagedForSpecialistAsync(
            int specialistId,
            PagedQuery query,
            ResearchResultStatus? status = null)
        {
            var scopedQuery = _context.Set<ResearchResult>()
                .AsNoTracking()
                .Where(r => r.EnteredById == specialistId);

            return BuildPagedResearchResultsAsync(scopedQuery, query, status, includePatientInfo: true);
        }


        /// <inheritdoc />
        public async Task<Attachment?> GetResearchResultAttachmentForPatientAsync(
            Guid attachmentId,
            int patientId,
            CancellationToken cancellationToken)
        {
            return await _context.Set<Attachment>()
                .AsNoTracking()
                .Include(a => a.ResearchResult)
                    .ThenInclude(r => r!.Patient)
                .FirstOrDefaultAsync(
                    a => a.Id == attachmentId &&
                         a.ResearchResultId != null &&
                         a.ResearchResult != null &&
                         a.ResearchResult.PatientId == patientId,
                    cancellationToken);
        }

        /// <inheritdoc />
        public async Task<Attachment?> GetResearchResultAttachmentForGeneralPractitionerAsync(
            Guid attachmentId,
            int generalPractitionerId,
            CancellationToken cancellationToken)
        {
            return await _context.Set<Attachment>()
                .AsNoTracking()
                .Include(a => a.ResearchResult)
                    .ThenInclude(r => r!.Patient)
                .FirstOrDefaultAsync(
                    a => a.Id == attachmentId &&
                         a.ResearchResultId != null &&
                         a.ResearchResult != null &&
                         a.ResearchResult.Patient != null &&
                         a.ResearchResult.Patient.GeneralPractitionerId == generalPractitionerId,
                    cancellationToken);
        }

        /// <inheritdoc />
        public async Task<Attachment?> GetResearchResultAttachmentForSpecialistAsync(
            Guid attachmentId,
            int specialistId,
            CancellationToken cancellationToken)
        {
            return await _context.Set<Attachment>()
                .AsNoTracking()
                .Include(a => a.ResearchResult)
                    .ThenInclude(r => r!.Patient)
                .FirstOrDefaultAsync(
                    a => a.Id == attachmentId &&
                         a.ResearchResultId != null &&
                         a.ResearchResult != null &&
                         a.ResearchResult.Patient != null &&
                         a.UploadedById == specialistId &&
                         a.ResearchResult.EnteredById == specialistId,
                    cancellationToken);
        }

        /// <inheritdoc />
        public async Task<ResearchResult?> GetResearchResultForUpdateAsync(
            int researchResultId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Set<ResearchResult>()
                .Include(r => r.Attachments)
                .FirstOrDefaultAsync(r => r.Id == researchResultId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<ResearchResultOverviewResponseDTO> AddResearchResultAsync(
            ResearchResult researchResult,
            CancellationToken cancellationToken = default)
        {
            await _context.Set<ResearchResult>().AddAsync(researchResult, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            var created = await _context.Set<ResearchResult>()
                .AsNoTracking()
                .Include(r => r.EnteredBy)
                .Include(r => r.Attachments)
                .SingleAsync(r => r.Id == researchResult.Id, cancellationToken);

            return MapToOverviewResponse(created);
        }

        /// <inheritdoc />
        public async Task<ResearchResultOverviewResponseDTO> UpdateResearchResultAsync(
            ResearchResult researchResult,
            IReadOnlyCollection<Attachment> attachmentsToRemove,
            CancellationToken cancellationToken = default)
        {
            try
            {
                SyncAttachmentStates(
                    researchResult.Attachments,
                    attachmentsToRemove);

                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                var affectedEntries = string.Join(
                    ", ",
                    ex.Entries.Select(e => $"{e.Metadata.ClrType.Name} ({e.State})"));

                throw new DbUpdateConcurrencyException(
                    $"Concurrency conflict while updating research result {researchResult.Id} ({affectedEntries}).",
                    ex);
            }
            catch (DbUpdateException ex)
            {
                throw new DbUpdateException(
                    $"Database error while updating research result {researchResult.Id}.",
                    ex);
            }

            var saved = await _context.Set<ResearchResult>()
                .AsNoTracking()
                .Include(r => r.EnteredBy)
                .Include(r => r.Attachments)
                .SingleAsync(r => r.Id == researchResult.Id, cancellationToken);

            return MapToOverviewResponse(saved);
        }

        /// <inheritdoc />
        public async Task DeleteResearchResultAsync(
            ResearchResult researchResult,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(researchResult);

            try
            {
                foreach (var attachment in researchResult.Attachments.ToList())
                {
                    var entry = _context.ChangeTracker.Entries<Attachment>()
                        .FirstOrDefault(e => e.Entity.Id == attachment.Id);

                    if (entry is not null)
                    {
                        entry.State = EntityState.Deleted;
                    }
                    else
                    {
                        _context.Entry(attachment).State = EntityState.Deleted;
                    }
                }

                _context.Set<ResearchResult>().Remove(researchResult);
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                var affectedEntries = string.Join(
                    ", ",
                    ex.Entries.Select(e => $"{e.Metadata.ClrType.Name} ({e.State})"));

                throw new DbUpdateConcurrencyException(
                    $"Concurrency conflict while deleting research result {researchResult.Id} ({affectedEntries}).",
                    ex);
            }
            catch (DbUpdateException ex)
            {
                throw new DbUpdateException(
                    $"Database error while deleting research result {researchResult.Id}.",
                    ex);
            }
        }

        private const string LikeEscape = "\\";

        /// <summary>Escapes the LIKE wildcards in a search term so that <c>%</c> and <c>_</c> are matched literally.</summary>
        private static string EscapeLikePattern(string term) =>
            term.Replace(LikeEscape, LikeEscape + LikeEscape)
                .Replace("%", LikeEscape + "%")
                .Replace("_", LikeEscape + "_")
                .Replace("[", LikeEscape + "[");

        /// <summary>
        /// Marks removed attachments as <see cref="EntityState.Deleted"/> and promotes newly attached
        /// entries with pre-assigned IDs from <see cref="EntityState.Modified"/> to <see cref="EntityState.Added"/>.
        /// </summary>
        private void SyncAttachmentStates(
            ICollection<Attachment> currentAttachments,
            IReadOnlyCollection<Attachment> attachmentsToRemove)
        {
            var idsToRemove = attachmentsToRemove.Select(a => a.Id).ToHashSet();

            foreach (var attachment in attachmentsToRemove)
            {
                currentAttachments.Remove(attachment);

                var entry = _context.ChangeTracker.Entries<Attachment>()
                    .FirstOrDefault(e => e.Entity.Id == attachment.Id);

                if (entry is not null)
                {
                    entry.State = EntityState.Deleted;
                }
                else
                {
                    _context.Attach(attachment);
                    _context.Entry(attachment).State = EntityState.Deleted;
                }
            }

            var activeAttachmentIds = currentAttachments.Select(a => a.Id).ToHashSet();

            foreach (var entry in _context.ChangeTracker.Entries<Attachment>())
            {
                if (!idsToRemove.Contains(entry.Entity.Id) &&
                    activeAttachmentIds.Contains(entry.Entity.Id) &&
                    entry.State == EntityState.Modified)
                {
                    entry.State = EntityState.Added;
                }
            }
        }

        private static ResearchResultOverviewResponseDTO MapToOverviewResponse(
            ResearchResult entity,
            bool includePatientInfo = false)
        {
            return new ResearchResultOverviewResponseDTO
            {
                Id = entity.Id,
                Status = entity.Status,
                Type = entity.Type,
                Value = entity.Value,
                Note = entity.Note,
                ReleasedAt = entity.ReleasedAt.HasValue
                    ? ConvertDateTimeTo.DutchTime(entity.ReleasedAt.Value)
                    : null,
                EnteredByName = ($"{entity.EnteredBy.FirstName} {entity.EnteredBy.LastName}").Trim(),
                Attachments = entity.Attachments
                    .OrderByDescending(a => a.UploadedAt)
                    .Select(a => new ResearchResultAttachmentResponseDTO
                    {
                        Id = a.Id,
                        FileName = a.FileName,
                        ContentType = a.ContentType,
                        SizeInBytes = a.SizeInBytes,
                        UploadedAt = ConvertDateTimeTo.DutchTime(a.UploadedAt)
                    })
                    .ToList(),
                Patient = includePatientInfo && entity.Patient != null
                    ? new ResearchResultPatientResponseDTO
                    {
                        Id = entity.Patient.Id,
                        Name = entity.Patient.User != null
                            ? ($"{entity.Patient.User.FirstName} {entity.Patient.User.LastName}").Trim()
                            : string.Empty,
                        Bsn = entity.Patient.Bsn,
                        Email = entity.Patient.User!.Email
                    }
                    : null,
            };
        }

        /// <remarks>
        /// Searches across result type, value, note, and the entering user's first or last name when <see cref="PagedQuery.Search"/> is provided.
        /// Converts <c>ReleasedAt</c> and attachment <c>UploadedAt</c> timestamps to Dutch local time.
        /// </remarks>
        private async Task<PagedResult<ResearchResultOverviewResponseDTO>> BuildPagedResearchResultsAsync(
            IQueryable<ResearchResult> baseQuery,
            PagedQuery query,
            ResearchResultStatus? status,
            bool includePatientInfo = false)
        {
            var page = query.Page;
            var pageSize = query.PageSize;

            if (status.HasValue)
            {
                baseQuery = baseQuery.Where(r => r.Status == status.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = EscapeLikePattern(query.Search.Trim());
                baseQuery = baseQuery.Where(r =>
                    EF.Functions.Like(r.Type, $"%{term}%", LikeEscape) ||
                    EF.Functions.Like(r.Value ?? string.Empty, $"%{term}%", LikeEscape) ||
                    EF.Functions.Like(r.Note ?? string.Empty, $"%{term}%", LikeEscape) ||
                    EF.Functions.Like(r.EnteredBy.FirstName, $"%{term}%", LikeEscape) ||
                    EF.Functions.Like(r.EnteredBy.LastName, $"%{term}%", LikeEscape) ||
                    (r.Patient != null && (
                        EF.Functions.Like(r.Patient.Bsn ?? string.Empty, $"%{term}%", LikeEscape) ||
                        (r.Patient.User != null && (
                            EF.Functions.Like(r.Patient.User.FirstName ?? string.Empty, $"%{term}%", LikeEscape) ||
                            EF.Functions.Like(r.Patient.User.LastName ?? string.Empty, $"%{term}%", LikeEscape) ||
                            EF.Functions.Like(r.Patient.User.Email ?? string.Empty, $"%{term}%", LikeEscape)
                        ))
                    )));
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
                    ReleasedAt = r.ReleasedAt.HasValue
                        ? ConvertDateTimeTo.DutchTime(r.ReleasedAt.Value)
                        : null,
                    EnteredByName = (r.EnteredBy.FirstName + " " + r.EnteredBy.LastName).Trim(),
                    Attachments = r.Attachments
                        .OrderByDescending(a => a.UploadedAt)
                        .Select(a => new ResearchResultAttachmentResponseDTO
                        {
                            Id = a.Id,
                            FileName = a.FileName,
                            ContentType = a.ContentType,
                            SizeInBytes = a.SizeInBytes,
                            UploadedAt = ConvertDateTimeTo.DutchTime(a.UploadedAt)
                        })
                        .ToList(),
                    Patient = includePatientInfo && r.Patient != null
                        ? new ResearchResultPatientResponseDTO
                        {
                            Id = r.Patient.Id,
                            Name = r.Patient.User != null
                                  ? ($"{r.Patient.User.FirstName} {r.Patient.User.LastName}").Trim()
                                  : string.Empty,
                            Bsn = r.Patient.Bsn,
                            Email = r.Patient.User!.Email
                        }
                        : null,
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

        /// <summary>
        /// Applies sorting to a <see cref="ResearchResult"/> query based on <paramref name="sortBy"/> and <paramref name="sortDescending"/>.
        /// Always appends <c>Id</c> as a final deterministic tiebreaker for stable pagination.
        /// </summary>
        /// <param name="source">The filtered research result query to sort.</param>
        /// <param name="sortBy">Optional sort column name (<c>type</c>, <c>status</c>, or <c>released_at</c>, case-insensitive).</param>
        /// <param name="sortDescending">When <see langword="true"/>, reverses the primary sort direction.</param>
        /// <returns>An ordered queryable sequence of <see cref="ResearchResult"/> items.</returns>
        private static IOrderedQueryable<ResearchResult> ApplyOrdering(
            IQueryable<ResearchResult> source,
            string? sortBy,
            bool sortDescending)
        {
            return sortBy?.ToLowerInvariant() switch
            {
                "type" => sortDescending
                    ? source.OrderByDescending(r => r.Type)
                            .ThenByDescending(r => r.ReleasedAt)
                            .ThenByDescending(r => r.Id)
                    : source.OrderBy(r => r.Type)
                            .ThenByDescending(r => r.ReleasedAt)
                            .ThenByDescending(r => r.Id),
                "released_at" => sortDescending
                    ? source.OrderByDescending(r => r.ReleasedAt)
                            .ThenBy(r => r.Type)
                            .ThenByDescending(r => r.Id)
                    : source.OrderBy(r => r.ReleasedAt)
                            .ThenBy(r => r.Type)
                            .ThenByDescending(r => r.Id),
                _ => sortDescending
                    ? source.OrderByDescending(r => r.Status)
                            .ThenBy(r => r.Type)
                            .ThenByDescending(r => r.ReleasedAt)
                            .ThenByDescending(r => r.Id)
                    : source.OrderBy(r => r.Status)
                            .ThenBy(r => r.Type)
                            .ThenByDescending(r => r.ReleasedAt)
                            .ThenByDescending(r => r.Id)
            };
        }
    }
}