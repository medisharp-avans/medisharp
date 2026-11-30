
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class CalendarConnectionRepository : Repository<Specialist>, ICalendarConnectionRepository
    {
        public CalendarConnectionRepository(AppDbContext context)
            : base(context)
        {
        }

        /// <inheritdoc />
        public async Task<Specialist?> GetConnectionUser(int userId)
        {
            return await _context.Specialists.FirstOrDefaultAsync(x => x.UserId == userId);
        }

        /// <inheritdoc />
        public async Task<Specialist> UpdateUserCalendarConnection(Specialist specialist, string encryptedUrl)
        {
            specialist.EncryptedIcalUrl = encryptedUrl;
            await _context.SaveChangesAsync();

            return specialist;
        }

        /// <inheritdoc />
        public async Task DisconnectAsync(int userId)
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _context.Database.BeginTransactionAsync();

                var specialist = await _context.Specialists
                    .FirstOrDefaultAsync(s => s.UserId == userId);

                if (specialist == null) return;

                await _context.ExternalCalendarEvents
                    .Where(e => e.SpecialistId == specialist.Id)
                    .ExecuteDeleteAsync();

                specialist.EncryptedIcalUrl = null;
                specialist.LastSyncedUtc = null;

                await _context.SaveChangesAsync();

                await tx.CommitAsync();
            });
        }
    }
}
