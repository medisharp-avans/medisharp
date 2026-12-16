
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class CalendarEventRepository(AppDbContext context) : Repository<ExternalCalendarEvent>(context), ICalendarEventRepository
    {
        /// <inheritdoc />
        public async Task<List<ExternalCalendarEvent>> GetBySpecialistAndRangeAsync(int specialistId, DateTime fromUtc, DateTime toUtc)
        {
            return await _context.ExternalCalendarEvents
                .Where(e => e.SpecialistId == specialistId && e.StartUtc >= fromUtc && e.StartUtc <= toUtc)
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task SyncEventsAsync(
            int specialistId,
            DateTime fromUtc,
            DateTime toUtc,
            Dictionary<string, ExternalCalendarEvent> fetchedEvents,
            Specialist connection, DateTime? synchronizedAtUtc, CancellationToken cancellationToken)
        {
            var existingEvents = await _context.ExternalCalendarEvents
                .Where(e => e.SpecialistId == specialistId && e.StartUtc <= toUtc && e.EndUtc > fromUtc)
                .ToListAsync(cancellationToken);

            // 1. Delete appointments that are not within the Ical feed annymore
            var toDelete = existingEvents
                .Where(e => !fetchedEvents.ContainsKey(e.ExternalUid))
                .ToList();

            _context.ExternalCalendarEvents.RemoveRange(toDelete);

            // 2. Update existing or add new one
            var existingMap = existingEvents.ToDictionary(e => e.ExternalUid);
            foreach (var (uid, incoming) in fetchedEvents)
            {
                if (existingMap.TryGetValue(uid, out var current))
                {
                    current.Title = incoming.Title;
                    current.StartUtc = incoming.StartUtc;
                    current.EndUtc = incoming.EndUtc;
                    current.IsAllDay = incoming.IsAllDay;
                }
                else
                {
                    _context.ExternalCalendarEvents.Add(incoming);
                }
            }

            if (synchronizedAtUtc is DateTime completedAt)
            {
                var entry = _context.Entry(connection);
                if (entry.State == EntityState.Detached)
                    _context.Specialists.Attach(connection);
                connection.LastSyncedUtc = completedAt;
                entry.Property(s => s.LastSyncedUtc).IsModified = true;
            }

            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
