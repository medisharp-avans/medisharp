using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Repositories;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration
{
    /// <summary>Integratietests op de echte testdatabase: koppelen en volledig ontkoppelen van een agenda.</summary>
    [TestClass]
    public class CalendarConnectionRepositoryTests : DatabaseTestBase
    {
        private const string DeVries = "Dr. De Vries";
        private const string Bakker = "Dr. Bakker";

        private static readonly DateTime Start = new(2027, 3, 10, 9, 0, 0, DateTimeKind.Utc);

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        // =========================================================
        // Helpers
        // =========================================================

        private async Task<Specialist> SpecialistAsync(string fullName)
        {
            var specialists = await DbContext.Set<Specialist>()
                .Include(s => s.User)
                .ToListAsync();

            return specialists.Single(s => s.User.FullName == fullName);
        }

        private async Task SeedAsync(int specialistId, string encryptedUrl, int eventCount)
        {
            var specialist = await DbContext.Set<Specialist>()
                .SingleAsync(s => s.Id == specialistId);

            specialist.EncryptedIcalUrl = encryptedUrl;

            for (var i = 0; i < eventCount; i++)
            {
                DbContext.Set<ExternalCalendarEvent>().Add(new ExternalCalendarEvent
                {
                    SpecialistId = specialistId,
                    ExternalUid = $"uid-{specialistId}-{i}",
                    Title = "Bezet",
                    StartUtc = Start.AddDays(i),
                    EndUtc = Start.AddDays(i).AddHours(1)
                });
            }

            await DbContext.SaveChangesAsync();
            DbContext.ChangeTracker.Clear();
        }

        private static async Task<(int Connections, int Events)> CountsAsync(int specialistId)
        {
            await using var verify = TestDatabase.CreateDbContext();
            return (
                await verify.Set<Specialist>().CountAsync(s =>
                    s.Id == specialistId && s.EncryptedIcalUrl != null),
                await verify.Set<ExternalCalendarEvent>().CountAsync(e => e.SpecialistId == specialistId));
        }

        // =========================================================
        // UpdateUserCalendarConnection
        // =========================================================

        [TestMethod]
        public async Task UpdateUserCalendarConnection_GeenBestaandeKoppeling_MaaktNieuweAan()
        {
            // Arrange
            var specialist = await SpecialistAsync(DeVries);
            await using var context = TestDatabase.CreateDbContext();
            var repository = new CalendarConnectionRepository(context);
            var connectedSpecialist = await repository.GetConnectionUser(specialist.UserId);

            Assert.IsNotNull(connectedSpecialist);

            // Act
            var result = await repository.UpdateUserCalendarConnection(connectedSpecialist, "versleuteld-1");

            // Assert
            Assert.AreEqual(specialist.Id, result.Id);
            Assert.AreEqual("versleuteld-1", result.EncryptedIcalUrl);
            Assert.AreEqual(1, (await CountsAsync(specialist.Id)).Connections);
        }

        [TestMethod]
        public async Task UpdateUserCalendarConnection_BestaandeKoppeling_UpdatetDeUrlZonderDuplicaat()
        {
            // Arrange
            var specialist = await SpecialistAsync(DeVries);
            await SeedAsync(specialist.Id, "oud", eventCount: 0);

            await using var context = TestDatabase.CreateDbContext();
            var repository = new CalendarConnectionRepository(context);
            var existing = await repository.GetConnectionUser(specialist.UserId);
            Assert.IsNotNull(existing);

            // Act
            var result = await repository.UpdateUserCalendarConnection(existing, "nieuw");

            // Assert
            Assert.AreEqual(existing.Id, result.Id);
            await using var verify = TestDatabase.CreateDbContext();
            var newspecialist = await verify.Set<Specialist>()
                .AsNoTracking()
                .SingleAsync(s => s.Id == specialist.Id);

            Assert.AreEqual("nieuw", newspecialist.EncryptedIcalUrl);
            Assert.AreEqual(1, (await CountsAsync(specialist.Id)).Connections);
        }

        // =========================================================
        // DisconnectAsync
        // =========================================================

        [TestMethod]
        public async Task DisconnectAsync_VerwijdertKoppelingEnAlleEventsVanDeSpecialist()
        {
            // Arrange
            var specialist = await SpecialistAsync(DeVries);
            await SeedAsync(specialist.Id, "versleuteld", eventCount: 3);
            Assert.AreEqual((1, 3), await CountsAsync(specialist.Id));

            await using var context = TestDatabase.CreateDbContext();
            var repository = new CalendarConnectionRepository(context);

            // Act
            await repository.DisconnectAsync(specialist.UserId);

            // Assert
            Assert.AreEqual((0, 0), await CountsAsync(specialist.Id));

            await using var verify = TestDatabase.CreateDbContext();
            var newspecialist = await verify.Set<Specialist>()
                .SingleAsync(s => s.Id == specialist.Id);

            Assert.IsNull(newspecialist.EncryptedIcalUrl);
            Assert.IsNull(newspecialist.LastSyncedUtc);
        }

        [TestMethod]
        public async Task DisconnectAsync_LaatKoppelingEnEventsVanAndereSpecialistOngemoeid()
        {
            // Arrange
            var devries = await SpecialistAsync(DeVries);
            var bakker = await SpecialistAsync(Bakker);
            await SeedAsync(devries.Id, "versleuteld-1", eventCount: 2);
            await SeedAsync(bakker.Id, "versleuteld-2", eventCount: 4);

            await using var context = TestDatabase.CreateDbContext();
            var repository = new CalendarConnectionRepository(context);

            // Act
            await repository.DisconnectAsync(devries.UserId);

            // Assert
            Assert.AreEqual((0, 0), await CountsAsync(devries.Id));
            Assert.AreEqual((1, 4), await CountsAsync(bakker.Id));
        }

        [TestMethod]
        public async Task DisconnectAsync_ZonderKoppeling_GooitGeenFoutEnRaaktAndereDataNiet()
        {
            // Arrange
            var devries = await SpecialistAsync(DeVries);
            var bakker = await SpecialistAsync(Bakker);
            await SeedAsync(bakker.Id, "versleuteld", eventCount: 2);

            await using var context = TestDatabase.CreateDbContext();
            var repository = new CalendarConnectionRepository(context);

            // Act
            await repository.DisconnectAsync(devries.UserId);

            // Assert
            Assert.AreEqual((0, 0), await CountsAsync(devries.Id));
            Assert.AreEqual((1, 2), await CountsAsync(bakker.Id));
        }

        [TestMethod]
        public async Task GetConnectionUser_ZonderKoppeling_GeeftSpecialistZonderAgendaTerug()
        {
            // Arrange
            var specialist = await SpecialistAsync(DeVries);
            await using var context = TestDatabase.CreateDbContext();
            var repository = new CalendarConnectionRepository(context);

            // Act
            var result = await repository.GetConnectionUser(specialist.UserId);

            // Assert
            Assert.IsNotNull(result);
            Assert.AreEqual(specialist.Id, result.Id);
            Assert.IsNull(result.EncryptedIcalUrl);
        }
    }
}