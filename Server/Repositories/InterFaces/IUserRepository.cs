using Server.Models;

namespace Server.Repositories.InterFaces
{
    public interface IUserRepository : IRepository<User>
    {
        Task<User?> GetByEmailAsync(string email);

    
        Task UpdatePasswordHashAsync(User user, string passwordHash);

        
        Task UpdateLastLoginAsync(User user, DateTime loggedInAt);
    }
}
