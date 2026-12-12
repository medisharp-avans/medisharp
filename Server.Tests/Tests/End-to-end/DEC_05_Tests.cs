
//using Microsoft.EntityFrameworkCore;
//using OpenQA.Selenium;
//using Server.Models.Enums.Claims;
//using Server.Tests.PageModels;
//using Server.Tests.PageModels.AppointmentPages;
//using Server.Tests.PageModels.ClaimPages;
//using Server.Tests.TestDb;
//using Server.Tests.TestDb.QueryHelpers;
//using Server.Tests.Utils;

//namespace Server.Tests.Tests.EndToEnd
//{
//    [TestClass]
//    public class DEC_05_Tests : EndToEndTestBase
//    {
//        private const string SpecialistEmail = "dr.devries@test.nl";
//        private const string AdministrationEmail = "sanne.medewerker@test.nl";

//        private const string PatientName = "Piet Bakker";
//        private const string CorrectionPatientName = "Emma de Vries";

//        protected override Func<DbContext, Task>? GetTestDataInitializer()
//        {
//            return TestDEC2DataInitializer.SeedAsync;
//        }

//        // AC-DEC-05_1

//        [TestMethod]
//        public async Task TC_DEC_05_1_1_ClaimAppearsAfterCompletedAppointment()
//        {
//            // Arrange
//            var appointmentId = await CompleteTestAppointmentAsync();

//            // Act
//            var claimId = await DecQueries.ClaimIdForAppointmentAsync(appointmentId);

//            // Assert
//            Assert.AreEqual(
//                ClaimStatus.ToReview,
//                await DecQueries.ClaimStatusAsync(claimId));

//            Assert.AreEqual(
//                1,
//                await DecQueries.CountClaimLinesForAppointmentAsync(appointmentId));

//            Assert.AreEqual(
//                150m,
//                await DecQueries.SubmittedAmountAsync(
//                    await DecQueries.ClaimLineIdForAppointmentAsync(appointmentId)));
//        }

//        [TestMethod]
//        public async Task TC_DEC_05_1_2_ClaimDetailsAreVisibleInOverview()
//        {
//            // Arrange
//            var appointmentId = await CompleteTestAppointmentAsync();
//            var claimId = await DecQueries.ClaimIdForAppointmentAsync(appointmentId);

//            // Act
//            var claimsPage = LoginAsAdministrationEmployee();

//            // Assert
//            Assert.IsTrue(claimsPage.IsTableVisible);
//            Assert.AreEqual("Te controleren", claimsPage.GetClaimStatus(claimId));

//            StringAssert.Contains(
//                claimsPage.GetClaimRowText(claimId),
//                PatientName);
//        }

//        [TestMethod]
//        public async Task TC_DEC_05_1_3_ClaimDetailsCanBeOpened()
//        {
//            // Arrange
//            var appointmentId = await CompleteTestAppointmentAsync();
//            var claimId = await DecQueries.ClaimIdForAppointmentAsync(appointmentId);

//            var claimsPage = LoginAsAdministrationEmployee();

//            // Act
//            var detailsPage = claimsPage.OpenClaim(claimId);

//            // Assert
//            Assert.IsTrue(detailsPage.IsOpen);
//            Assert.AreEqual(PatientName, detailsPage.Patient);
//            Assert.IsTrue(detailsPage.HasLines);
//            Assert.AreEqual("Te controleren", detailsPage.ClaimStatus);
//        }

//        // AC-DEC-05_2

//        [TestMethod]
//        public async Task TC_DEC_05_2_1_SubmittedAmountCanBeCorrected()
//        {
//            // Arrange
//            var claimsPage = LoginAsAdministrationEmployee();
//            var (claimId, claimLineId) = await OpenEmmaClaimAsync();
//            var detailsPage = claimsPage.OpenClaim(claimId);

//            // Act
//            detailsPage.EditAmount(claimLineId);
//            detailsPage.EnterAmount(claimLineId, "125");
//            detailsPage.SaveAmount(claimLineId);

//            // Assert
//            Assert.AreEqual(
//                125m,
//                await DecQueries.SubmittedAmountAsync(claimLineId));
//        }

//        [TestMethod]
//        public async Task TC_DEC_05_2_2_CorrectedAmountRemainsSaved()
//        {
//            // Arrange
//            var claimsPage = LoginAsAdministrationEmployee();
//            var (claimId, claimLineId) = await OpenEmmaClaimAsync();

//            var detailsPage = claimsPage.OpenClaim(claimId);

//            detailsPage.EditAmount(claimLineId);
//            detailsPage.EnterAmount(claimLineId, "125");
//            detailsPage.SaveAmount(claimLineId);
//            detailsPage.Close();

//            // Act
//            var reopenedDetails = new ClaimsPage(Driver)
//                .Open()
//                .OpenClaim(claimId);

//            // Assert
//            Assert.AreEqual(
//                125m,
//                await DecQueries.SubmittedAmountAsync(claimLineId));

//            Assert.IsFalse(
//                reopenedDetails.GetSubmittedAmount(claimLineId).Contains("300"));
//        }

//        [TestMethod]
//        public async Task TC_DEC_05_2_3_CorrectionCanBeCancelled()
//        {
//            // Arrange
//            var claimsPage = LoginAsAdministrationEmployee();
//            var (claimId, claimLineId) = await OpenEmmaClaimAsync();

//            var detailsPage = claimsPage.OpenClaim(claimId);

//            // Act
//            detailsPage.EditAmount(claimLineId);
//            detailsPage.EnterAmount(claimLineId, "125");
//            detailsPage.CancelAmount(claimLineId);

//            // Assert
//            Assert.AreEqual(
//                300m,
//                await DecQueries.SubmittedAmountAsync(claimLineId));

//            Assert.IsFalse(
//                Driver.FindElements(
//                    By.CssSelector(
//                        $"[data-testid='claim-details-amount-input-{claimLineId}'] input"))
//                    .Any());
//        }

//        [TestMethod]
//        public async Task TC_DEC_05_2_4_InvalidAmountIsRejected()
//        {
//            // Arrange
//            var claimsPage = LoginAsAdministrationEmployee();
//            var (claimId, claimLineId) = await OpenEmmaClaimAsync();

//            var detailsPage = claimsPage.OpenClaim(claimId);
//            detailsPage.DisableBrowserValidation();

//            // Act
//            detailsPage.EditAmount(claimLineId);
//            detailsPage.EnterAmount(claimLineId, "0");
//            detailsPage.SaveAmount(claimLineId);

//            // Assert
//            Assert.AreEqual("Vul een geldig bedrag in.", detailsPage.ErrorText);

//            Assert.AreEqual(
//                300m,
//                await DecQueries.SubmittedAmountAsync(claimLineId));
//        }

//        [TestMethod]
//        public async Task TC_DEC_05_2_5_ErrorIsShownWhenSavingFails()
//        {
//            // Arrange
//            var claimsPage = LoginAsAdministrationEmployee();
//            var (claimId, claimLineId) = await OpenEmmaClaimAsync();

//            var detailsPage = claimsPage.OpenClaim(claimId);

//            detailsPage.EditAmount(claimLineId);
//            detailsPage.EnterAmount(claimLineId, "125");

//            // Simulate that the claim line no longer exists when the API receives the update.
//            await DecQueries.DeleteClaimLineAsync(claimLineId);

//            // Act
//            detailsPage.SaveAmount(claimLineId);

//            // Assert
//            Assert.IsNotNull(detailsPage.ErrorText);

//            StringAssert.Contains(
//                detailsPage.ErrorText!,
//                "Het bedrag kon niet worden bijgewerkt");
//        }

//        // Helpers

//        private async Task<int> CompleteTestAppointmentAsync()
//        {
//            var appointmentId = await DecQueries.AppointmentIdAsync(PatientName);

//            var dutchDate = TimeZoneInfo.ConvertTime(
//                DateTime.UtcNow,
//                TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam")).Date;

//            var specialistDriver = ExtraBrowser.Start();

//            try
//            {
//                new LoginPage(specialistDriver).LoginAs(SpecialistEmail);

//                var appointmentsPage = new SpecialistAppointmentsPage(specialistDriver);
//                appointmentsPage.Open();

//                appointmentsPage.WaitForDay(dutchDate, ["12:00"]);
//                appointmentsPage.Complete(appointmentId);
//                appointmentsPage.WaitForStatus(appointmentId, "Voltooid"); 
//            }
//            finally
//            {
//                specialistDriver.Quit();
//                specialistDriver.Dispose();
//            }

//            return appointmentId;
//        }

//        private ClaimsPage LoginAsAdministrationEmployee()
//        {
//            new LoginPage(Driver).LoginAs(AdministrationEmail);

//            return new ClaimsPage(Driver).Open();
//        }

//        private static async Task<(int ClaimId, int ClaimLineId)> OpenEmmaClaimAsync()
//        {
//            var claimId =
//                await DecQueries.ClaimIdForPatientAsync(CorrectionPatientName);

//            var claimLineId =
//                await DecQueries.ClaimLineIdForClaimAsync(claimId);

//            return (claimId, claimLineId);
//        }
//    }
//}
