using Server.Models;

namespace Server.Repositories.InterFaces
{
    public interface IRefreshTokenRepository : IRepository<RefreshToken>
    {
        Task<RefreshToken?> GetByHashAsync(string tokenHash);

        
        Task<RefreshToken> CreateAsync(int userId, string tokenHash, DateTime createdAt, DateTime expiresAt);

        Task RevokeAsync(RefreshToken token, DateTime revokedAt);

        Task RevokeAllByUserAsync(int userId, DateTime revokedAt);

        Task DeleteExpiredByUserAsync(int userId, DateTime now);
    }
}
