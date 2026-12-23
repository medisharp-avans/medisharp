using Microsoft.AspNetCore.Authorization;
using Server.Models.Enums;

namespace Server.Authorization
{
    /// <summary>
    /// Like [Authorize(Roles = "...")], but takes <see cref="UserRole"/> values instead of a comma separated string,
    /// so a role cannot be misspelled and no nameof(...) + "," concatenation is needed.
    /// Example: [AuthorizeRoles(UserRole.Patient, UserRole.Huisarts)]
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
    public sealed class AuthorizeRolesAttribute : AuthorizeAttribute
    {
        public AuthorizeRolesAttribute(params UserRole[] roles)
        {
            Roles = string.Join(",", roles);
        }
    }
}
