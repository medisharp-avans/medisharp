using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Claims;
using Server.Models.DTO.Common;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Repositories;
using Server.Repositories.Claims;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration.Claims
{
    /// <summary>
    /// Covers the search, sort and paging of the claims overview (DEC-01) against the test database,
    /// with the four claims of DecOverviewTestDataInitializer (identified by their policy number).
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimRepositoryTests : DatabaseTestBase
    {
        private ClaimRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return DecOverviewTestDataInitializer.SeedAsync;
        }

        [TestInitialize]
        public void CreateSut()
        {
            _sut = new ClaimRepository(DbContext);
        }

        private async Task<string[]> PolicyNumbersAsync(PagedQuery query, ClaimStatus? status = null)
        {
            var (items, _) = await _sut.GetOverviewPageAsync(query, status);
            return [.. items.Select(i => i.PolicyNumber)];
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_CountsAndSumsTheLines_AndLeavesReviewerEmptyWhenNotReviewed()
        {
            // TC-DEC-01_2_2: 300 + 120 = 420.
            var (items, _) = await _sut.GetOverviewPageAsync(new PagedQuery());
            var row = items.Single(i => i.PolicyNumber == "POLIS-BBB");

            Assert.AreEqual(2, row.LineCount);
            Assert.AreEqual(420m, row.TotalAmount);
            Assert.AreEqual("Emma de Vries", row.PatientName);
            Assert.IsNull(row.ReviewedByName);
            Assert.AreEqual("Sanne Medewerker", items.Single(i => i.PolicyNumber == "POLIS-AAA").ReviewedByName);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_PatientWithoutAccount_ShowsAndFindsTheNameOfThePatient()
        {
            // A patient referred by a GP has no account yet (UserId is null), but can already have a claim.
            var existing = await DbContext.Set<Patient>().AsNoTracking().FirstAsync();
            var patient = new Patient
            {
                FirstName = "Klaas",
                NamePrefix = "van der",
                LastName = "Berg",
                Bsn = "100000004",
                IsTemporaryPatient = true,
                Address = "Teststraat 2",
                City = "Breda",
                GeneralPractitionerId = existing.GeneralPractitionerId
            };
            DbContext.Set<Patient>().Add(patient);
            await DbContext.SaveChangesAsync();

            var specialistId = await DbContext.Set<Specialist>().Select(s => s.Id).FirstAsync();
            var appointment = new Appointment
            {
                PatientId = patient.Id,
                SpecialistId = specialistId,
                StartTime = DecOverviewTestDataInitializer.Now.Date.AddDays(-6).AddHours(9),
                EndTime = DecOverviewTestDataInitializer.Now.Date.AddDays(-6).AddHours(10),
                Status = AppointmentStatus.Voltooid
            };
            DbContext.Set<Appointment>().Add(appointment);
            await DbContext.SaveChangesAsync();

            DbContext.Set<Claim>().Add(new Claim
            {
                PatientId = patient.Id,
                PolicyNumber = "POLIS-EEE",
                Status = ClaimStatus.ReadyToSend,
                CreatedAt = DecOverviewTestDataInitializer.Now,
                LastModifiedAt = DecOverviewTestDataInitializer.Now,
                ClaimLines = [new ClaimLine { AppointmentId = appointment.Id, SubmittedAmount = 50m }]
            });
            await DbContext.SaveChangesAsync();

            var (items, totalCount) = await _sut.GetOverviewPageAsync(new PagedQuery { Search = "van der Berg" });

            Assert.AreEqual(1, totalCount);
            Assert.AreEqual("POLIS-EEE", items.Single().PolicyNumber);
            Assert.AreEqual("Klaas van der Berg", items.Single().PatientName);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_WithoutSortColumn_PutsToReviewClaimsFirst()
        {
            string[] expected = ["POLIS-DDD", "POLIS-BBB", "POLIS-AAA", "POLIS-CCC"];
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery()));
        }

        [TestMethod]
        [DataRow(ClaimStatus.ToReview, new[] { "POLIS-DDD", "POLIS-BBB" })]
        [DataRow(ClaimStatus.ReadyToSend, new[] { "POLIS-CCC" })]
        [DataRow(ClaimStatus.Processed, new[] { "POLIS-AAA" })]
        public async Task GetOverviewPageAsync_StatusFilter_ReturnsOnlyClaimsWithThatStatus(ClaimStatus status, string[] expected)
        {
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery(), status));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_StatusFilterAndSearch_CountsOnlyRowsMatchingBoth()
        {
            var (items, totalCount) = await _sut.GetOverviewPageAsync(new PagedQuery { Search = "jansen" }, ClaimStatus.Processed);

            Assert.AreEqual(1, totalCount);
            Assert.AreEqual("POLIS-AAA", items.Single().PolicyNumber);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_SortOnPatientDescending_SortsByNameThenClaimNumber()
        {
            string[] expected = ["POLIS-CCC", "POLIS-AAA", "POLIS-DDD", "POLIS-BBB"];
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery
            {
                SortBy = "Patient",
                SortDescending = true
            }));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_SortOnStatus_UsesTheWorkflowOrder()
        {
            string[] expected = ["POLIS-BBB", "POLIS-DDD", "POLIS-CCC", "POLIS-AAA"];
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery { SortBy = "status" }));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_SortOnTotalAmount_SortsOnTheSumOfTheLines()
        {
            string[] expected = ["POLIS-DDD", "POLIS-CCC", "POLIS-AAA", "POLIS-BBB"];
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery { SortBy = "TotalAmount" }));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_TellsPerClaimWhetherItMayBeSubmitted()
        {
            var (items, _) = await _sut.GetOverviewPageAsync(new PagedQuery());
            var blocks = items.ToDictionary(i => i.PolicyNumber, i => i.SubmitBlock);

            Assert.AreEqual(ClaimSubmitBlock.AlreadySubmitted, blocks["POLIS-AAA"]);
            Assert.AreEqual(ClaimSubmitBlock.AlreadySubmitted, blocks["POLIS-BBB"]);
            // Ready to send, but the test appointments have no referral and so no treatment code.
            Assert.AreEqual(ClaimSubmitBlock.TreatmentWithoutCode, blocks["POLIS-CCC"]);
            Assert.AreEqual(ClaimSubmitBlock.NotReadyToSend, blocks["POLIS-DDD"]);
        }

        [TestMethod]
        [DataRow(false, new[] { "POLIS-AAA", "POLIS-BBB", "POLIS-CCC", "POLIS-DDD" })]
        [DataRow(true, new[] { "POLIS-BBB", "POLIS-AAA", "POLIS-CCC", "POLIS-DDD" })]
        public async Task GetOverviewPageAsync_SortOnSubmittedAt_KeepsClaimsThatWereNeverSubmittedLast(bool descending, string[] expected)
        {
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery
            {
                SortBy = "SubmittedAt",
                SortDescending = descending
            }));
        }

        [TestMethod]
        [DataRow("jansen", new[] { "POLIS-DDD", "POLIS-AAA" })]
        [DataRow("POLIS-CCC", new[] { "POLIS-CCC" })]
        [DataRow("sanne", new[] { "POLIS-AAA", "POLIS-CCC" })]
        [DataRow("   ", new[] { "POLIS-DDD", "POLIS-BBB", "POLIS-AAA", "POLIS-CCC" })]
        [DataRow("bestaat niet", new string[0])]
        public async Task GetOverviewPageAsync_SearchesPatientPolicyAndReviewer_CaseInsensitive(string search, string[] expected)
        {
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery { Search = search }));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_SearchOnClaimNumber_FindsThatClaim()
        {
            var claimId = await DbContext.Claims
                .Where(c => c.PolicyNumber == "POLIS-BBB")
                .Select(c => c.Id)
                .SingleAsync(TestContext.CancellationToken);

            string[] expected = ["POLIS-BBB"];
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery { Search = $"#{claimId}" }));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_ReturnsTheRequestedPageAndTheCounts()
        {
            var (items, totalCount) = await _sut.GetOverviewPageAsync(new PagedQuery { Page = 2, PageSize = 3 });

            Assert.HasCount(1, items);
            Assert.AreEqual("POLIS-CCC", items[0].PolicyNumber);
            Assert.AreEqual(4, totalCount);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_Search_CountsOnlyTheMatches()
        {
            var (_, totalCount) = await _sut.GetOverviewPageAsync(new PagedQuery { Search = "Piet" });

            Assert.AreEqual(1, totalCount);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_UnknownSortColumn_UsesTheDefaultOrder()
        {
            string[] expected = ["POLIS-DDD", "POLIS-BBB", "POLIS-AAA", "POLIS-CCC"];
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery { SortBy = "bestaat-niet" }));
        }

        [TestMethod]
        public async Task CountToReviewAsync_CountsAllClaimsToReview()
        {
            Assert.AreEqual(2, await _sut.CountToReviewAsync());
        }
    }
}
