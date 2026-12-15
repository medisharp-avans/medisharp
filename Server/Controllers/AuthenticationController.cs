using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Server.Configuration;
using Server.Exceptions;
using Server.Extensions;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Services.InterFaces;
using System.Security.Claims;

namespace Server.Controllers
{
    /// <summary>Login and information about the logged in user.</summary>
    [ApiController]
    [Route("api/")]
    public class AuthenticationController(IAuthService authService, ILogger<AuthenticationController> logger) : ControllerBase
    {
        private ObjectResult AccountLocked() => StatusCode(StatusCodes.Status423Locked, ErrorResponseDTO.AccountLocked);

        /// <summary>Step 1: checks email address and password and emails a verification code (PRI-04).</summary>
        /// <response code="200">Credentials correct; a code was sent. Continue with <c>POST /api/login/verify</c>.</response>
        /// <response code="400">The request is invalid (missing fields).</response>
        /// <response code="401">Wrong credentials, or the account is inactive.</response>
        /// <response code="423">The account is blocked after 5 wrong passwords in a row (BEH-03); set a new password via <c>POST /api/password/forgot</c>.</response>
        /// <response code="429">Too many attempts from this IP address; try again later (see Retry-After).</response>
        /// <response code="503">The verification code could not be emailed (check the SMTP settings in the server log).</response>
        [HttpPost("login")]
        [RequiresFeature(Feature.Login)]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.LoginPolicy)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        [ProducesResponseType<LoginChallengeDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ErrorResponseDTO>(StatusCodes.Status423Locked)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> Login(LoginRequestDTO request)
        {
            LoginChallengeDTO? result;
            try
            {
                result = await authService.LoginAsync(request);
            }
            catch (AccountLockedException)
            {
                return AccountLocked();
            }
            catch (EmailDeliveryException ex)
            {
                logger.LogError(ex, "Sending the login code failed. Check the SMTP settings (SMTP__Username must be a full email address).");
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { message = "De verificatiecode kon niet worden verstuurd. Probeer het later opnieuw." });
            }

            if (result is null)
                return Unauthorized(new { message = "Ongeldige inloggegevens." });

            return Ok(result);
        }

        /// <summary>Step 2: checks the emailed verification code and returns the JWT.</summary>
        /// <response code="200">Code correct; the response contains the JWT.</response>
        /// <response code="400">The request is invalid (code is not 6 digits).</response>
        /// <response code="401">Wrong or expired code, or too many attempts.</response>
        /// <response code="423">The account was blocked after the password step.</response>
        /// <response code="429">Too many attempts from this IP address; try again later (see Retry-After).</response>
        [HttpPost("login/verify")]
        [RequiresFeature(Feature.TwoFactor)]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.LoginPolicy)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        [ProducesResponseType<LoginResponseDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ErrorResponseDTO>(StatusCodes.Status423Locked)]
        public async Task<IActionResult> VerifyLogin(VerifyLoginRequestDTO request)
        {
            LoginResponseDTO? result;
            try
            {
                result = await authService.VerifyLoginAsync(request);
            }
            catch (AccountLockedException)
            {
                return AccountLocked();
            }

            if (result is null)
                return Unauthorized(new { message = "Ongeldige of verlopen verificatiecode." });

            return Ok(result);
        }

        /// <summary>Swaps a refresh token for a new JWT and refresh token, extending the session.</summary>
        /// <response code="200">New JWT and new refresh token; the old refresh token no longer works.</response>
        /// <response code="400">The request is invalid (missing refresh token).</response>
        /// <response code="401">Unknown, expired or already used refresh token. Log in again.</response>
        /// <response code="423">The account is blocked; the session has ended.</response>
        [HttpPost("login/refresh")]
        [RequiresFeature(Feature.Login)]
        [AllowAnonymous]
        [ProducesResponseType<LoginResponseDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ErrorResponseDTO>(StatusCodes.Status423Locked)]
        public async Task<IActionResult> Refresh(RefreshTokenRequestDTO request)
        {
            LoginResponseDTO? result;
            try
            {
                result = await authService.RefreshAsync(request);
            }
            catch (AccountLockedException)
            {
                return AccountLocked();
            }

            if (result is null)
                return Unauthorized(new { message = "Sessie is verlopen. Log opnieuw in." });

            return Ok(result);
        }

        /// <summary>Ends the session: the refresh token stops working. The JWT stays valid until it expires (a few minutes).</summary>
        /// <response code="204">Logged out (also when the token was unknown or already revoked).</response>
        /// <response code="400">The request is invalid (missing refresh token).</response>
        [HttpPost("logout")]
        [RequiresFeature(Feature.Login)]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Logout(RefreshTokenRequestDTO request)
        {
            await authService.LogoutAsync(request);
            return NoContent();
        }

        /// <summary>Emails a link to set a new password (BEH-03). Also for a blocked account.</summary>
        /// <response code="202">Always the same answer, also for an unknown email address, so nobody can find out which accounts exist.</response>
        /// <response code="400">The request is invalid (missing or invalid email address).</response>
        /// <response code="429">Too many attempts from this IP address; try again later (see Retry-After).</response>
        /// <response code="503">The email could not be sent (check the SMTP settings in the server log).</response>
        [HttpPost("password/forgot")]
        [RequiresFeature(Feature.PasswordReset)]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.LoginPolicy)]
        [ProducesResponseType(StatusCodes.Status202Accepted)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequestDTO request)
        {
            try
            {
                await authService.RequestPasswordResetAsync(request);
            }
            catch (EmailDeliveryException ex)
            {
                logger.LogError(ex, "Sending the password reset email failed. Check the SMTP settings.");
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { message = "De e-mail kon niet worden verstuurd. Probeer het later opnieuw." });
            }

            return Accepted();
        }

        /// <summary>Sets a new password with the token from the email. Lifts a block and ends all sessions (BEH-03).</summary>
        /// <response code="204">Password changed; log in with the new password.</response>
        /// <response code="400">Invalid request, or the link is unknown, expired or already used.</response>
        /// <response code="429">Too many attempts from this IP address; try again later (see Retry-After).</response>
        [HttpPost("password/reset")]
        [RequiresFeature(Feature.PasswordReset)]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitOptions.LoginPolicy)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<IActionResult> ResetPassword(ResetPasswordRequestDTO request)
        {
            if (!await authService.ResetPasswordAsync(request))
                return BadRequest(new { message = "Deze link is ongeldig of verlopen. Vraag een nieuwe link aan." });

            return NoContent();
        }

        /// <summary>Returns the user that belongs to the JWT in the Authorization header.</summary>
        /// <response code="200">The logged in user.</response>
        /// <response code="401">No valid token, or the user no longer exists or is inactive.</response>
        [HttpGet("me")]
        [RequiresFeature(Feature.Login)]
        [Authorize]
        [ProducesResponseType<AuthUserDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Me()
        {
            if (!User.TryGetUserId(out var userId))
                return Unauthorized();

            var user = await authService.GetCurrentUserAsync(userId);
            return user is null ? Unauthorized() : Ok(user);
        }
    }
}
