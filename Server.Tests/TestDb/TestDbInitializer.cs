
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Enums;

namespace Server.Tests.TestDb
{
    /// <summary>
    /// Provides shared test data utilities and the default test password.
    /// </summary>
    public static class TestDbInitializer
    {
        /// <summary>The password of every test user.</summary>
        public const string Password = "Test123!";

        private static readonly PasswordHasher<User> PasswordHasher = new();

        /// <summary>
        /// Creates an active test user with the shared test password.
        /// </summary>
        public static User CreateUser(
            string surName,
            string lastName,
            string fullName,
            string email,
            UserRole role)
        {
            var user = new User
            {
                FirstName = surName,
                LastName = lastName,
                FullName = fullName,
                Email = email,
                Role = role,
                IsActive = true,
                IsLockedOut = false
            };

            user.PasswordHash = PasswordHasher.HashPassword(
                user,
                Password
            );

            return user;
        }
    }
}
