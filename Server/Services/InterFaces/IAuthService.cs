using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces
{
    public interface IAuthService
    {
        /// Checks the credentials and emails a verification code. Returns <c>null</c> when the login fails
        /// (unknown user, wrong password or inactive account). The reason is not returned on purpose, so the caller cannot find out which accounts exist.
        /// Every wrong password is counted; the fifth in a row blocks the account (BEH-03).
        /// <exception cref="Server.Exceptions.AccountLockedException">The account is blocked: already before this attempt
        /// (the password is then not checked), or by this fifth wrong password.</exception>
        Task<LoginChallengeDTO?> LoginAsync(LoginRequestDTO request);

        /// Checks the emailed code and returns a JWT and a refresh token, or <c>null</c> when the code is wrong, expired or tried too often.
        /// <exception cref="Server.Exceptions.AccountLockedException">The account was blocked after the password step.</exception>
        Task<LoginResponseDTO?> VerifyLoginAsync(VerifyLoginRequestDTO request);

        /// Swaps a refresh token for a new JWT and a new refresh token (the old one stops working).
        /// Returns <c>null</c> when the token is unknown, expired, already used, or the user is inactive.
        /// Presenting an already used token ends all sessions of that user.
        /// <exception cref="Server.Exceptions.AccountLockedException">The account is blocked; all its sessions are ended.</exception>
        Task<LoginResponseDTO?> RefreshAsync(RefreshTokenRequestDTO request);

        /// Emails a link to set a new password (BEH-03). Does nothing for an unknown or inactive email address,
        /// so the caller cannot find out which accounts exist.
        /// <exception cref="Server.Exceptions.EmailDeliveryException">The email could not be sent.</exception>
        Task RequestPasswordResetAsync(ForgotPasswordRequestDTO request);

        /// Sets the new password with the token from the link, lifts a block and ends all sessions.
        /// Returns <c>false</c> when the token is unknown, expired or already used, or the account is inactive.
        Task<bool> ResetPasswordAsync(ResetPasswordRequestDTO request);

        /// <summary>True when the account of this user is blocked; used to refuse requests with a JWT that is still valid.</summary>
        Task<bool> IsLockedOutAsync(int userId);

        /// Revokes the refresh token, so the session cannot be extended any more. Unknown tokens are ignored.
        Task LogoutAsync(RefreshTokenRequestDTO request);

        /// <summary>Returns the user with the given id, or <c>null</c> when it does not exist or is inactive.</summary>
        Task<AuthUserDTO?> GetCurrentUserAsync(int userId);
    }
}
