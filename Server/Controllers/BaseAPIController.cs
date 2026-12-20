using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Server.Controllers
{
    /// <summary>
    /// Base class for the API controllers.
    /// The [Authorize] attribute here means: every endpoint needs a logged-in user (any role),
    /// unless the endpoint itself says [AllowAnonymous]. A controller that inherits this class is therefore closed by default.
    /// Which role may use it is set on the controller or the action itself, for example:
    /// [Authorize(Roles = nameof(UserRole.Administratiemedewerker))] on ClaimsController,
    /// [Authorize(Roles = nameof(UserRole.Specialist))] on the actions of PlanningController.
    /// Class and method attributes are combined with AND, so the role cannot be set here as well.
    /// </summary>
    [ApiController]
    [Authorize]
    [Produces("application/json")]
    // ApiExceptionHandler can answer any endpoint with a 500, so every endpoint documents it.
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public abstract class BaseApiController : ControllerBase
    {
    }
}
