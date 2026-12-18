using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Extensions;

namespace Server.Controllers
{
    /// <summary>Tells the client which features are on in this environment.</summary>
    [ApiController]
    [Route("api/features")]
    [AllowAnonymous]
    public class FeaturesController(IConfiguration configuration) : ControllerBase
    {
        /// <summary>Returns every configured feature flag with its value.</summary>
        /// <response code="200">The flags, e.g. <c>{ "notificaties": false }</c>. Empty when none are configured.</response>
        [HttpGet]
        [ProducesResponseType<Dictionary<string, bool>>(StatusCodes.Status200OK)]
        public IActionResult Get() => Ok(configuration.GetFeatureFlags());
    }
}
