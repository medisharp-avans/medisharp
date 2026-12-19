using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;
using Server.Models.DTO.Common;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Controllers
{
    /// <summary>
    /// User management for the system administrator (BEH-02, BEH-04): create, view, change, deactivate and reactivate accounts.
    /// </summary>
    /// <param name="service">The user management service; its exceptions become 400, 404 and 409 in ApiExceptionHandler.</param>
    [Route("api/users")]
    [RequiresFeature(Feature.UserManagement)]
    [Authorize(Roles = nameof(UserRole.Systeembeheerder))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public class UsersController(IUserManagementService service) : BaseApiController
    {
        /// <summary>
        /// One page of all accounts, active and deactivated, with optional search on name and email address.
        /// SortBy: Name, Email, Role, Status or LastLoginAt. Without a sort column active accounts come first, then by last name.
        /// </summary>
        /// <param name="query">Search, role and status filter, sort and page.</param>
        /// <response code="200">One page of accounts.</response>
        /// <response code="400">Invalid search, filter or paging values.</response>
        [HttpGet]
        [ProducesResponseType<PagedResult<UserAccountDTO>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PagedResult<UserAccountDTO>>> GetPage([FromQuery] UserQueryDTO query)
        {
            return Ok(await service.GetPageAsync(query));
        }

        /// <summary>One account.</summary>
        /// <param name="id">The id of the user.</param>
        /// <response code="200">The account.</response>
        /// <response code="404">There is no account with this id.</response>
        [HttpGet("{id:int}")]
        [ProducesResponseType<UserAccountDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserAccountDTO>> Get(int id)
        {
            return Ok(await service.GetAsync(id));
        }

        /// <summary>
        /// Creates an account for a new employee with a role (AC-BEH-02_1). The answer holds a random first password,
        /// which is shown once: give it to the employee. A role is required (AC-BEH-02_2); patient accounts are not made here.
        /// </summary>
        /// <param name="request">Name, email address, role and (for a specialist) specialism.</param>
        /// <response code="201">The account was created; the answer has the first password.</response>
        /// <response code="400">A field is missing or invalid, for example no role, or the role Patient.</response>
        /// <response code="409">Another account (also a deactivated one) has this email address.</response>
        [HttpPost]
        [ProducesResponseType<CreatedUserDTO>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<CreatedUserDTO>> Create(CreateUserRequestDTO request)
        {
            var created = await service.CreateAsync(request);
            return CreatedAtAction(nameof(Get), new { id = created.User.Id }, created);
        }

        /// <summary>Changes the name, email address or role of an account.</summary>
        /// <param name="id">The id of the user.</param>
        /// <param name="request">The new name, email address, role and (for a specialist) specialism.</param>
        /// <response code="200">The changed account.</response>
        /// <response code="400">A field is missing or invalid, or a role change to or from Patient.</response>
        /// <response code="404">There is no account with this id.</response>
        /// <response code="409">Another account has this email address, or the administrator changes their own role.</response>
        [HttpPut("{id:int}")]
        [ProducesResponseType<UserAccountDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<UserAccountDTO>> Update(int id, UpdateUserRequestDTO request)
        {
            return Ok(await service.UpdateAsync(id, request));
        }

        /// <summary>
        /// Deactivates an account (AC-BEH-04_1), for example when a patient died or an employee left. The user can no
        /// longer log in and open sessions end at once; the account and all its data are kept.
        /// </summary>
        /// <param name="id">The id of the user.</param>
        /// <response code="200">The deactivated account (also when it already was).</response>
        /// <response code="404">There is no account with this id.</response>
        /// <response code="409">The administrator tries to deactivate their own account.</response>
        [HttpPost("{id:int}/deactivate")]
        [ProducesResponseType<UserAccountDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<UserAccountDTO>> Deactivate(int id)
        {
            return Ok(await service.DeactivateAsync(id));
        }

        /// <summary>Makes a deactivated account active again, for example after a mistake.</summary>
        /// <param name="id">The id of the user.</param>
        /// <response code="200">The active account (also when it already was).</response>
        /// <response code="404">There is no account with this id.</response>
        [HttpPost("{id:int}/activate")]
        [ProducesResponseType<UserAccountDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserAccountDTO>> Activate(int id)
        {
            return Ok(await service.ActivateAsync(id));
        }
    }
}
