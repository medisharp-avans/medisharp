using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Server.Controllers;
using Server.Extensions;
using Server.Models.DTO.Requests;
using Server.Models.Enums;

namespace Server.Tests.Tests.Unit
{
    /// <summary>
    /// The attributes on UsersController that make the server refuse every role but the system administrator,
    /// and the check that no endpoint in the whole API can delete an account (BEH-04). The HTTP behaviour itself
    /// is tested in UserManagementApiTests.
    /// </summary>
    [TestClass]
    [TestCategory("BEH-04")]
    public class UserManagementAuthorizationTests : TestBase
    {
        private static readonly Type Controller = typeof(UsersController);

        private static IEnumerable<MethodInfo> Actions(Type controller) =>
            controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        [TestMethod]
        [TestCategory("AC-BEH-04_4")]
        [DataRow(UserRole.Systeembeheerder, true)]
        [DataRow(UserRole.Patient, false)]
        [DataRow(UserRole.Huisarts, false)]
        [DataRow(UserRole.Specialist, false)]
        [DataRow(UserRole.Ziekenhuismedewerker, false)]
        [DataRow(UserRole.Administratiemedewerker, false)]
        public void UsersController_AllowsOnlyTheSystemAdministrator(UserRole role, bool allowed)
        {
            var roles = Controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
                .SelectMany(a => (a.Roles ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                .ToArray();

            Assert.IsNotEmpty(roles, "UsersController does not limit the roles.");
            Assert.AreEqual(allowed, roles.Contains(role.ToString()));
            Assert.IsNull(Controller.GetCustomAttribute<AllowAnonymousAttribute>());
            Assert.IsEmpty(Actions(Controller).Where(a => a.GetCustomAttribute<AllowAnonymousAttribute>() != null).ToArray());
            // Actions may not set their own roles: that would widen access next to the controller's attribute.
            Assert.IsEmpty(Actions(Controller).Where(a => a.GetCustomAttribute<AuthorizeAttribute>() != null).ToArray());
        }

        [TestMethod]
        public void UsersController_IsBehindItsFeatureFlag()
        {
            Assert.AreEqual(Feature.UserManagement, Controller.GetCustomAttribute<RequiresFeatureAttribute>()?.Feature);
        }

        [TestMethod]
        [TestCategory("AC-BEH-04_2")]
        [TestCategory("AC-BEH-04_3")]
        public void NoControllerHasADeleteEndpointForAccounts()
        {
            var deleteActions = typeof(UsersController).Assembly.GetTypes()
                .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
                .SelectMany(t => Actions(t).Select(a => (Controller: t, Action: a)))
                .Where(x => x.Action.GetCustomAttributes<HttpMethodAttribute>().Any(h => h.HttpMethods.Contains("DELETE")))
                .Where(x => x.Controller == Controller
                            || x.Controller.Name.Contains("User", StringComparison.OrdinalIgnoreCase)
                            || x.Controller.Name.Contains("Account", StringComparison.OrdinalIgnoreCase)
                            || x.Controller.Name.Contains("Auth", StringComparison.OrdinalIgnoreCase))
                .Select(x => $"{x.Controller.Name}.{x.Action.Name}")
                .ToArray();

            Assert.IsEmpty(deleteActions, $"Accounts may only be deactivated, never deleted: {string.Join(", ", deleteActions)}.");
        }

        [TestMethod]
        [TestCategory("AC-BEH-02_2")]
        public void CreateRequest_WithoutRole_FailsValidationWithAClearMessage()
        {
            var request = new CreateUserRequestDTO { FirstName = "Sanne", LastName = "de Wit", Email = "sanne@test.nl", Role = null };

            var errors = Validate(request);

            Assert.IsTrue(errors.Any(e => e.MemberNames.Contains(nameof(CreateUserRequestDTO.Role))
                                          && e.ErrorMessage == UserFormDTO.RoleRequiredMessage));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow((Specialism)999)]
        public void CreateRequest_SpecialistWithoutValidSpecialism_FailsValidation(Specialism? specialism)
        {
            var request = new CreateUserRequestDTO
            {
                FirstName = "Sanne", LastName = "de Wit", Email = "sanne@test.nl", Role = UserRole.Specialist,
                Specialism = specialism,
            };

            Assert.IsTrue(Validate(request).Any(e => e.MemberNames.Contains(nameof(CreateUserRequestDTO.Specialism))));
        }

        [TestMethod]
        [DataRow("", "de Wit", "sanne@test.nl")]
        [DataRow("   ", "de Wit", "sanne@test.nl")]
        [DataRow("Sanne", " ", "sanne@test.nl")]
        [DataRow("Sanne", "de Wit", "geen-email")]
        public void CreateRequest_MissingOrInvalidField_FailsValidation(string firstName, string lastName, string email)
        {
            var request = new CreateUserRequestDTO
            {
                FirstName = firstName, LastName = lastName, Email = email, Role = UserRole.Ziekenhuismedewerker,
            };

            Assert.IsNotEmpty(Validate(request));
        }

        [TestMethod]
        public void CreateRequest_Complete_IsValid()
        {
            var request = new CreateUserRequestDTO
            {
                FirstName = "Sanne", LastName = "de Wit", Email = "sanne@test.nl", Role = UserRole.Ziekenhuismedewerker,
            };

            Assert.IsEmpty(Validate(request));
        }

        private static List<ValidationResult> Validate(object request)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
            // TryValidateObject skips IValidatableObject when an attribute already failed, the same as MVC does.
            if (results.Count == 0 && request is IValidatableObject validatable)
                results.AddRange(validatable.Validate(new ValidationContext(request)));
            return results;
        }
    }
}
