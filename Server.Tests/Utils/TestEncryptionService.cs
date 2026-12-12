
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Server.Data;
using Server.Services;
using Server.Services.InterFaces;

namespace Server.Tests.Utils
{
    public static class TestEncryptionService
    {
        public static readonly IEncryptionService Instance =
            new EncryptionService(new EphemeralDataProtectionProvider());

        /// <summary>
        /// Encrypts with the key ring in the test database, the same one the API (end-to-end tests) uses.
        /// <see cref="Instance"/> has its own keys that only live in the test process, so use that one for
        /// integration tests and this one for data an API process has to read.
        /// </summary>
        public static string Encrypt(AppDbContext dbContext, string value, string purpose) =>
            WithDatabaseKeyRing(dbContext, service => service.Encrypt(value, purpose));

        /// <summary>Decrypts with the key ring in the test database, the counterpart of <see cref="Encrypt"/>.</summary>
        public static string Decrypt(AppDbContext dbContext, string encryptedValue, string purpose) =>
            WithDatabaseKeyRing(dbContext, service => service.Decrypt(encryptedValue, purpose));

        private static string WithDatabaseKeyRing(AppDbContext dbContext, Func<IEncryptionService, string> action)
        {
            var connectionString = dbContext.Database
                .GetDbConnection()
                .ConnectionString;

            var services = new ServiceCollection();

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(connectionString));

            services.AddDataProtection()
                .SetApplicationName("Medisharp")
                .PersistKeysToDbContext<AppDbContext>();

            services.AddScoped<IEncryptionService, EncryptionService>();

            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();

            return action(scope.ServiceProvider.GetRequiredService<IEncryptionService>());
        }
    }
}
