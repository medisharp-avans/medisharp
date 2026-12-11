
using Microsoft.EntityFrameworkCore;
using Server.Models.DTO.Common;
using Server.Models.Enums.Claims_and_invoices;
using Server.Repositories;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Covers the search, sort and paging of the claims overview (DEC-01) against the test database,
    /// with the four claims of TestDECDataInitializer (identified by their policy number).
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimRepositoryTests : DatabaseTestBase
    {
        private ClaimRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return TestDECDataInitializer.SeedAsync;
        }

        [TestInitialize]
        public void CreateSut()
        {
            _sut = new ClaimRepository(DbContext, TestEncryptionService.Instance);
        }

        private string DecryptPolicyNumber(string encryptedPolicyNumber) =>
            TestDECDataInitializer.EncryptionService.Decrypt(
                encryptedPolicyNumber,
                "ClaimPolicyNumbers");

        private async Task<string[]> PolicyNumbersAsync(PagedQuery query, ClaimStatus? status = null)
        {
            var (items, _) = await _sut.GetOverviewPageAsync(query, status);
            return [.. items.Select(i => DecryptPolicyNumber(i.PolicyNumber))];
        }

        private async Task<int> GetHospitalEmployeeIdAsync()
        {
            return await DbContext.HospitalEmployees
                .Select(e => e.Id)
                .SingleAsync(TestContext.CancellationToken);
        }

        private async Task<int> GetClaimIdAsync(string patientEmail, ClaimStatus status)
        {
            return await DbContext.Claims
                .Where(c => c.Patient.User.Email == patientEmail && c.Status == status)
                .Select(c => c.Id)
                .SingleAsync(TestContext.CancellationToken);
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_CountsAndSumsTheLines_AndLeavesReviewerEmptyWhenNotReviewed()
        {
            // TC-DEC-01_2_2: 300 + 120 = 420.
            var (items, _) = await _sut.GetOverviewPageAsync(new PagedQuery());
            var row = items.Single(i => DecryptPolicyNumber(i.PolicyNumber) == "POLIS-BBB");

            Assert.AreEqual(2, row.LineCount);
            Assert.AreEqual(420m, row.TotalAmount);
            Assert.AreEqual("Emma de Vries", row.PatientName);
            Assert.IsNull(row.ReviewedByName);
            Assert.AreEqual(
                "Sanne Medewerker",
                items.Single(i => DecryptPolicyNumber(i.PolicyNumber) == "POLIS-AAA").ReviewedByName);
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
        public async Task GetOverviewPageAsync_StatusFilter_ReturnsOnlyClaimsWithThatStatus(
            ClaimStatus status,
            string[] expected)
        {
            CollectionAssert.AreEqual(expected, await PolicyNumbersAsync(new PagedQuery(), status));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_StatusFilterAndSearch_CountsOnlyRowsMatchingBoth()
        {
            var (items, totalCount) = await _sut.GetOverviewPageAsync(
                new PagedQuery { Search = "jansen" },
                ClaimStatus.Processed);

            Assert.AreEqual(1, totalCount);
            Assert.AreEqual("POLIS-AAA", DecryptPolicyNumber(items.Single().PolicyNumber));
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
        [DataRow("jansen", new[] { "POLIS-DDD", "POLIS-AAA" })]
        [DataRow("sanne", new[] { "POLIS-AAA", "POLIS-CCC" })]
        [DataRow("   ", new[] { "POLIS-DDD", "POLIS-BBB", "POLIS-AAA", "POLIS-CCC" })]
        [DataRow("bestaat niet", new string[0])]
        public async Task GetOverviewPageAsync_SearchesPatientAndReviewer_CaseInsensitive(
            string search,
            string[] expected)
        {
            CollectionAssert.AreEqual(
                expected,
                await PolicyNumbersAsync(new PagedQuery { Search = search }));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_SearchOnClaimNumber_FindsThatClaim()
        {
            var claimId = await DbContext.Claims
                .Where(c => c.Patient.User.Email == "emma.devries@test.nl")
                .Select(c => c.Id)
                .SingleAsync(TestContext.CancellationToken);

            string[] expected = ["POLIS-BBB"];

            CollectionAssert.AreEqual(
                expected,
                await PolicyNumbersAsync(new PagedQuery { Search = claimId.ToString() }));
        }

        [TestMethod]
        public async Task GetOverviewPageAsync_ReturnsTheRequestedPageAndTheCounts()
        {
            var (items, totalCount) = await _sut.GetOverviewPageAsync(
                new PagedQuery { Page = 2, PageSize = 3 });

            Assert.HasCount(1, items);
            Assert.AreEqual("POLIS-CCC", DecryptPolicyNumber(items[0].PolicyNumber));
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
            CollectionAssert.AreEqual(
                expected,
                await PolicyNumbersAsync(new PagedQuery { SortBy = "bestaat-niet" }));
        }

        [TestMethod]
        public async Task CountToReviewAsync_CountsAllClaimsToReview()
        {
            Assert.AreEqual(2, await _sut.CountToReviewAsync());
        }

        [TestMethod]
        public async Task GetHospitalEmployeeIdByUserIdAsync_ExistingUser_ReturnsHospitalEmployeeId()
        {
            var employee = await DbContext.HospitalEmployees
                .SingleAsync(TestContext.CancellationToken);

            var result = await _sut.GetHospitalEmployeeIdByUserIdAsync(employee.UserId);

            Assert.AreEqual(employee.Id, result);
        }

        [TestMethod]
        public async Task GetHospitalEmployeeIdByUserIdAsync_NonExistingUser_ReturnsNull()
        {
            var result = await _sut.GetHospitalEmployeeIdByUserIdAsync(int.MaxValue);

            Assert.IsNull(result);
        }

        [TestMethod]
        public async Task UpdateStatus_ToReadyToSend_UpdatesStatusAndReviewer()
        {
            var claimId = await GetClaimIdAsync("emma.devries@test.nl", ClaimStatus.ToReview);
            var employeeId = await GetHospitalEmployeeIdAsync();

            var originalLastModifiedAt = await DbContext.Claims
                .Where(c => c.Id == claimId)
                .Select(c => c.LastModifiedAt)
                .SingleAsync(TestContext.CancellationToken);

            await _sut.UpdateStatus(claimId, employeeId, ClaimStatus.ReadyToSend);

            var updatedClaim = await DbContext.Claims
                .AsNoTracking()
                .SingleAsync(c => c.Id == claimId, TestContext.CancellationToken);

            Assert.AreEqual(ClaimStatus.ReadyToSend, updatedClaim.Status);
            Assert.AreEqual(employeeId, updatedClaim.ReviewedById);
            Assert.IsTrue(updatedClaim.LastModifiedAt >= originalLastModifiedAt);
        }

        [TestMethod]
        public async Task UpdateStatus_ToReview_UpdatesStatusAndClearsReviewer()
        {
            var claimId = await GetClaimIdAsync("piet.bakker@test.nl", ClaimStatus.ReadyToSend);
            var employeeId = await GetHospitalEmployeeIdAsync();

            await _sut.UpdateStatus(claimId, employeeId, ClaimStatus.ToReview);

            var updatedClaim = await DbContext.Claims
                .AsNoTracking()
                .SingleAsync(c => c.Id == claimId, TestContext.CancellationToken);

            Assert.AreEqual(ClaimStatus.ToReview, updatedClaim.Status);
            Assert.IsNull(updatedClaim.ReviewedById);
        }

        [TestMethod]
        public async Task UpdateStatus_NonExistingClaim_ThrowsKeyNotFoundException()
        {
            var employeeId = await GetHospitalEmployeeIdAsync();

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => _sut.UpdateStatus(int.MaxValue, employeeId, ClaimStatus.ReadyToSend));
        }

        [TestMethod]
        public async Task UpdateStatus_ProcessedClaim_ThrowsInvalidOperationException()
        {
            var claimId = await GetClaimIdAsync("jan.jansen@test.nl", ClaimStatus.Processed);
            var employeeId = await GetHospitalEmployeeIdAsync();

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => _sut.UpdateStatus(claimId, employeeId, ClaimStatus.ToReview));
        }

        [TestMethod]
        public async Task UpdateStatus_SameStatus_ThrowsInvalidOperationException()
        {
            var claimId = await GetClaimIdAsync("emma.devries@test.nl", ClaimStatus.ToReview);
            var employeeId = await GetHospitalEmployeeIdAsync();

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => _sut.UpdateStatus(claimId, employeeId, ClaimStatus.ToReview));
        }
    }
}
