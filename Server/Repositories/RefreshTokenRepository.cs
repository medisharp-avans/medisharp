using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class RefreshTokenRepository(AppDbContext context) : Repository<RefreshToken>(context), IRefreshTokenRepository
    {
        public async Task<RefreshToken?> GetByHashAsync(string tokenHash)
        {
            return await _dbSet.FirstOrDefaultAsync(t => t.TokenHash == tokenHash);
        }

        public async Task<RefreshToken> CreateAsync(int userId, string tokenHash, DateTime createdAt, DateTime expiresAt)
        {
            var token = new RefreshToken
            {
                UserId = userId,
                TokenHash = tokenHash,
                CreatedAt = createdAt,
                ExpiresAt = expiresAt
            };

            await _dbSet.AddAsync(token);
            await _context.SaveChangesAsync();
            return token;
        }

        public async Task RevokeAsync(RefreshToken token, DateTime revokedAt)
        {
            token.RevokedAt = revokedAt;
            await _context.SaveChangesAsync();
        }

        public async Task RevokeAllByUserAsync(int userId, DateTime revokedAt)
        {
            var tokens = await _dbSet.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync();
            foreach (var token in tokens)
                token.RevokedAt = revokedAt;

            await _context.SaveChangesAsync();
        }

        public async Task DeleteExpiredByUserAsync(int userId, DateTime now)
        {
            var expired = await _dbSet
                .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt <= now)
                .ToListAsync();
            _dbSet.RemoveRange(expired);

            await _context.SaveChangesAsync();
        }
    }
}
