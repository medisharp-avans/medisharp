using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Models.Enums;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AppointmentPages;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.EndToEnd
{
    [TestClass]

    public class AFS_11_Tests : EndToEndTestBase
    {
        private const string DeVries = "Dr. De Vries";
        private const string DeVriesEmail = "devries.a@test.nl";

        [TestMethod]
        public void AC_AFS_11_1_Priveblokkade_staat_als_niet_beschikbaar_in_rooster()
        {
            // Given: Dr. De Vries heeft een privéblokkade op een vaste datum en tijd
            // (zet deze klaar met je data initializer)

            // When: de administratie logt in en opent het rooster van Dr. De Vries
            // (gebruik je page models)

            // Then: het geblokkeerde tijdslot staat als niet beschikbaar
            Assert.Fail("Nog niet geïmplementeerd");
        }
    }
}
