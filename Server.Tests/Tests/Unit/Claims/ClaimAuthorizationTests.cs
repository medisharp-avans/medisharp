using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Server.Controllers;
using Server.Controllers.Claims;
using Server.Models.Enums;

namespace Server.Tests.Tests.Unit.Claims
{
    /// <summary>
    /// AC-DEC-01_3: only the hospital administration (role Administratiemedewerker) may work with claims. Checks the authorization attributes on ClaimsController,
    /// because those make the server refuse every other role (403) and anyone who is not logged in (401).
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimAuthorizationTests : TestBase
    {
        private static readonly Type Controller = typeof(ClaimsController);

        /// <summary>The roles of the [Authorize] attribute on the controller; empty when it has none.</summary>
        private static string[] AllowedRoles() =>
        [
            .. Controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
                .SelectMany(a => (a.Roles ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        ];

        [TestMethod]
        [TestCategory("TC-DEC-01_3_4")]
        public void ClaimsController_RequiresALoggedInUser()
        {
            var anonymousActions = Controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() != null)
                .Select(m => m.Name)
                .ToArray();

            Assert.IsNull(Controller.GetCustomAttribute<AllowAnonymousAttribute>(), "ClaimsController is [AllowAnonymous].");
            Assert.IsEmpty(anonymousActions, $"Anonymous claim endpoints: {string.Join(", ", anonymousActions)}.");
            Assert.IsTrue(Controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any(), "ClaimsController has no [Authorize].");
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_3_3")]
        [DataRow(UserRole.Administratiemedewerker, true)]
        [DataRow(UserRole.Ziekenhuismedewerker, false)]
        [DataRow(UserRole.Patient, false)]
        [DataRow(UserRole.Huisarts, false)]
        [DataRow(UserRole.Specialist, false)]
        [DataRow(UserRole.Systeembeheerder, false)]
        public void ClaimsController_AllowsOnlyTheAdministration(UserRole role, bool allowed)
        {
            var roles = AllowedRoles();

            Assert.IsNotEmpty(roles, "ClaimsController does not limit the roles, so every logged-in user may submit claims.");
            Assert.AreEqual(allowed, roles.Contains(role.ToString()), $"Role {role} allowed: expected {allowed}.");
        }
    }
}
