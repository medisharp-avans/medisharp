using Microsoft.EntityFrameworkCore;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AppointmentPages;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;

namespace Server.Tests.Tests.EndToEnd
{
    [TestClass]
    public class AFS_11_Tests : EndToEndTestBase
    {
        private const string DeVries = "Dr. De Vries";
        private const string AdministrationEmail = "medewerker.a@test.nl";
        private static readonly DateTime PrivateBlockStart = new(2027, 1, 12, 14, 0, 0);

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public async Task ArrangePrivateBlockAsync()
        {
            await AfsAppointmentsQueries.BlockSpecialistExternalAsync(
                DeVries,
                PrivateBlockStart,
                PrivateBlockStart.AddHours(1));
        }

        [TestMethod]
        public async Task AC_AFS_11_1_Priveblokkade_staat_als_niet_beschikbaar_in_rooster()
        {
            var specialistId = await AfsAppointmentsQueries.SpecialistIdAsync(DeVries);

            new LoginPage(Driver).LoginAs(AdministrationEmail);

            var schedule = new SpecialistSchedulePage(Driver)
                .Open()
                .SelectSpecialist(specialistId, PrivateBlockStart);

            Assert.IsTrue(
                schedule.HasUnavailableIntervalAt("14:00"),
                "De privéblokkade moet als 'Niet beschikbaar' zichtbaar zijn in het rooster.");
        }
    }
}