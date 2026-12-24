using System.Buffers.Text;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Server.Options;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Repositories.Interfaces;
// Server.Models also has a Claim (an insurance claim); the JWT needs the security claim.
using Claim = System.Security.Claims.Claim;
using Server.Services.Interfaces;
using Server.Models.Users;

namespace Server.Services.Users
{
    public class AuthService(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher<User> passwordHasher,
        IOptions<JwtOptions> jwtOptions,
        TimeProvider timeProvider,
        IEmailService emailService,
        IMemoryCache cache,
        IOptions<PasswordResetOptions> passwordResetOptions) : IAuthService
    {
        public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
        public const int MaxCodeAttempts = 5;

        public const int MaxFailedLogins = 8;

        private readonly JwtOptions _jwt = jwtOptions.Value;
        private readonly PasswordResetOptions _passwordReset = passwordResetOptions.Value;

        /// <summary>A login waiting for its email code. Only the hash of the code is kept.</summary>
        private sealed class PendingLogin(int userId, byte[] codeHash, DateTime expiresAt)
        {
            public int UserId { get; } = userId;
            public byte[] CodeHash { get; } = codeHash;
            public DateTime ExpiresAt { get; } = expiresAt;
            public int Attempts;
        }

        private static string CacheKey(Guid challengeId) => $"login-2fa:{challengeId}";

        public async Task<LoginChallengeDTO?> LoginAsync(LoginRequestDTO request)
        {
            var user = await users.GetByEmailAsync(request.Email.Trim());
            if (user is null || !user.IsActive)
                return null;

            // A blocked account is refused before the password is checked, so guessing on does not help (AC-BEH-03_1).
            if (user.IsLockedOut)
                throw new AccountLockedException();

            var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            if (result == PasswordVerificationResult.Failed)
            {
                await users.RegisterFailedLoginAsync(user, MaxFailedLogins);
                if (user.IsLockedOut)
                {
                    // End the sessions that are still open, so a blocked account has no access anywhere.
                    await refreshTokens.RevokeAllByUserAsync(user.Id, timeProvider.GetUtcNow().UtcDateTime);
                    throw new AccountLockedException();
                }
                return null;
            }

            await users.ResetFailedLoginsAsync(user);

            // The hash was made with older settings; store it again with the current settings.
            if (result == PasswordVerificationResult.SuccessRehashNeeded)
                await users.UpdatePasswordHashAsync(user, passwordHasher.HashPassword(user, request.Password));

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            var challengeId = Guid.NewGuid();
            var expiresAt = timeProvider.GetUtcNow().UtcDateTime.Add(CodeLifetime);
            cache.Set(CacheKey(challengeId), new PendingLogin(user.Id, Hash(code), expiresAt), CodeLifetime);

            try
            {
                await emailService.SendAsync(
                    user.Email,
                    "Uw MediSharp verificatiecode",
                    $"Beste {user.FullName},\n\nUw verificatiecode is: {code}\n\n" +
                    $"De code is {CodeLifetime.TotalMinutes} minuten geldig. Heeft u niet geprobeerd in te loggen? " +
                    "Wijzig dan uw wachtwoord.\n\nMediSharp");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Wrong or missing SMTP settings, or the mail server is down: the code never arrives, so drop the challenge.
                cache.Remove(CacheKey(challengeId));
                throw new EmailDeliveryException("The verification code could not be sent.", ex);
            }

            return new LoginChallengeDTO
            {
                ChallengeId = challengeId,
                ExpiresAt = expiresAt,
                MaskedEmail = MaskEmail(user.Email)
            };
        }

        public async Task<LoginResponseDTO?> VerifyLoginAsync(VerifyLoginRequestDTO request)
        {
            var key = CacheKey(request.ChallengeId);
            if (!cache.TryGetValue(key, out PendingLogin? pending) || pending is null)
                return null;

            var now = timeProvider.GetUtcNow().UtcDateTime;
            if (now >= pending.ExpiresAt || Interlocked.Increment(ref pending.Attempts) > MaxCodeAttempts)
            {
                cache.Remove(key);
                return null;
            }

            if (!CryptographicOperations.FixedTimeEquals(pending.CodeHash, Hash(request.Code.Trim())))
                return null;

            // A code can be used once.
            cache.Remove(key);

            var user = await users.GetByIdAsync(pending.UserId);
            if (user is null || !user.IsActive)
                return null;

            // Blocked between the two steps (for example by wrong passwords on another device).
            if (user.IsLockedOut)
                throw new AccountLockedException();

            await users.UpdateLastLoginAsync(user, now);

            return await CreateSessionAsync(user, now);
        }

        public async Task<LoginResponseDTO?> RefreshAsync(RefreshTokenRequestDTO request)
        {
            var stored = await refreshTokens.GetByHashAsync(HashHex(request.RefreshToken));
            if (stored is null)
                return null;

            var now = timeProvider.GetUtcNow().UtcDateTime;

            // A token that was already used is presented again: it has probably been stolen.
            // End every session of this user, so the thief cannot continue either.
            if (stored.RevokedAt is not null)
            {
                await refreshTokens.RevokeAllByUserAsync(stored.UserId, now);
                return null;
            }

            if (!stored.IsActive(now))
                return null;

            // Rotation: the token can be used once.
            await refreshTokens.RevokeAsync(stored, now);

            var user = await users.GetByIdAsync(stored.UserId);
            if (user is null || !user.IsActive)
                return null;

            if (user.IsLockedOut)
            {
                await refreshTokens.RevokeAllByUserAsync(user.Id, now);
                throw new AccountLockedException();
            }

            return await CreateSessionAsync(user, now);
        }

        public async Task RequestPasswordResetAsync(ForgotPasswordRequestDTO request)
        {
            var user = await users.GetByEmailAsync(request.Email.Trim());
            if (user is null || !user.IsActive)
                return;

            // Only the hash is stored; the token itself is only in the email. A new request replaces the old link.
            var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
            var lifetime = TimeSpan.FromMinutes(_passwordReset.TokenMinutes);
            await users.SetPasswordResetTokenAsync(user, HashHex(token), timeProvider.GetUtcNow().UtcDateTime.Add(lifetime));

            var link = $"{_passwordReset.ClientUrl.TrimEnd('/')}/wachtwoord-herstellen?token={token}";
            var blocked = user.IsLockedOut
                ? "Uw account is geblokkeerd na te veel mislukte inlogpogingen. Met een nieuw wachtwoord wordt de blokkade opgeheven.\n\n"
                : "";

            try
            {
                await emailService.SendAsync(
                    user.Email,
                    "Nieuw wachtwoord instellen voor MediSharp",
                    $"Beste {user.FullName},\n\n{blocked}" +
                    $"Stel een nieuw wachtwoord in via deze link:\n{link}\n\n" +
                    $"De link is {_passwordReset.TokenMinutes} minuten geldig en werkt één keer. " +
                    "Heeft u dit niet aangevraagd? Dan kunt u deze e-mail negeren; uw wachtwoord blijft dan hetzelfde.\n\nMediSharp");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new EmailDeliveryException("The password reset email could not be sent.", ex);
            }
        }

        public async Task<bool> ResetPasswordAsync(ResetPasswordRequestDTO request)
        {
            var tokenHash = HashHex(request.Token.Trim());
            var user = await users.GetByPasswordResetTokenHashAsync(tokenHash);
            var now = timeProvider.GetUtcNow().UtcDateTime;
            if (user is null || !user.IsActive || user.PasswordResetTokenExpiresAt is null || now >= user.PasswordResetTokenExpiresAt)
                return false;

            if (!await users.ConsumePasswordResetTokenAsync(tokenHash, passwordHasher.HashPassword(user, request.NewPassword), now))
                return false;

            // Whoever knew the old password must not stay logged in.
            await refreshTokens.RevokeAllByUserAsync(user.Id, now);
            return true;
        }

        public async Task<SessionState> GetSessionStateAsync(int userId, string? roleClaim)
        {
            var state = await users.GetAccessStateAsync(userId);
            if (state is null || !state.IsActive)
                return SessionState.Ended;
            if (state.IsLockedOut)
                return SessionState.Locked;
            // The administrator changed the role: the JWT still carries the old rights, so it may not be used any more.
            return string.Equals(roleClaim, state.Role.ToString(), StringComparison.Ordinal)
                ? SessionState.Valid
                : SessionState.Ended;
        }

        public async Task LogoutAsync(RefreshTokenRequestDTO request)
        {
            var stored = await refreshTokens.GetByHashAsync(HashHex(request.RefreshToken));
            if (stored is null || stored.RevokedAt is not null)
                return;

            await refreshTokens.RevokeAsync(stored, timeProvider.GetUtcNow().UtcDateTime);
        }

        public async Task<AuthUserDTO?> GetCurrentUserAsync(int userId)
        {
            var user = await users.GetByIdAsync(userId);
            return user is { IsActive: true } ? ToDto(user) : null;
        }

        /// <summary>Creates a new JWT and a new refresh token, and stores the hash of the refresh token.</summary>
        private async Task<LoginResponseDTO> CreateSessionAsync(User user, DateTime now)
        {
            // Tidy up: expired tokens of this user are no longer needed.
            await refreshTokens.DeleteExpiredByUserAsync(user.Id, now);

            var refreshToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
            var refreshExpiresAt = now.AddMinutes(_jwt.RefreshTokenMinutes);
            await refreshTokens.CreateAsync(user.Id, HashHex(refreshToken), now, refreshExpiresAt);

            var expiresAt = now.AddMinutes(_jwt.ExpiresMinutes);
            return new LoginResponseDTO
            {
                Token = CreateToken(user, now, expiresAt),
                ExpiresAt = expiresAt,
                RefreshToken = refreshToken,
                RefreshTokenExpiresAt = refreshExpiresAt,
                User = ToDto(user)
            };
        }

        private string CreateToken(User user, DateTime now, DateTime expiresAt)
        {
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Email),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Token));
            var token = new JwtSecurityToken(
                issuer: _jwt.Issuer,
                audience: _jwt.Audience,
                claims: claims,
                notBefore: now,
                expires: expiresAt,
                signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private static byte[] Hash(string code) => SHA256.HashData(Encoding.UTF8.GetBytes(code));

        private static string HashHex(string token) => Convert.ToHexString(Hash(token));

        private static string MaskEmail(string email)
        {
            var at = email.IndexOf('@');
            return at <= 0 ? "***" : $"{email[0]}***{email[at..]}";
        }

        private static AuthUserDTO ToDto(User user) => new()
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role
        };
    }
}
