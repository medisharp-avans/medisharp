
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Server.Tests.TestDb
{
    /// <summary>
    /// Provides shared test data utilities and the default test password.
    /// </summary>
    public static class TestDbInitializer
    {
        /// <summary>The password of every test user.</summary>
        public const string Password = "Test123!";
        public const string GpEmail = "visser@test.nl";
        public const string StaffEmail = "medewerker.a@test.nl";

        // Hashing is slow on purpose and every test seeds about ten users with the same password,
        // so it is hashed once per test run. The API checks it the same way as any other hash.
        private static readonly string PasswordHash = new PasswordHasher<User>().HashPassword(new User(), Password);

        /// <summary>
        /// Creates an active test user with the shared test password.
        /// </summary>
        public static User CreateUser(
            string firstName,
            string lastName,
            string email,
            UserRole role)
        {
            var user = new User
            {
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                Role = role,
                IsLockedOut = false
            };

            user.PasswordHash = PasswordHash;

            return user;
        }
    }
}
