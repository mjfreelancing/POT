using AllOverIt.Assertion;
using AllOverIt.Extensions;
using AllOverIt.Logging.Extensions;
using AllOverIt.Patterns.Result;
using Pot.App.Concerns.Auth;
using Pot.App.Concerns.Time;
using Pot.App.Errors;
using Pot.App.Extensions;
using Pot.AspNetCore.Concerns.Auth.Models;
using Pot.Data.Entities;
using Pot.Data.Repositories.Otp;
using Pot.Data.Repositories.Users;
using Pot.Shared.Enumerations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;

namespace Pot.AspNetCore.Concerns.Auth.Services;

// AuthService flow summary.
//
// Purpose:
// - Orchestrate login, refresh, logout, and password-change behavior.
// - Persist refresh-token lifecycle in AuthSession rows using hashed refresh tokens.
// - Keep global access-token invalidation available through User.TokenVersion.
//
// Data model notes:
// - Access token: JWT, short-lived, validated against User.TokenVersion elsewhere in the pipeline.
// - Refresh token: opaque random value sent to the client; only SHA-256 hash is stored in the database.
// - AuthSession: one row per login event; refresh rotates within the same row.
//
// Method flow map:
// - LoginAsync:
//   1) Validate username/password and account status.
//   2) Choose the session identifier up front and issue new access/refresh tokens bound to it.
//   3) Create AuthSession with that RowId, refresh-token hash, expiry, and request metadata.
//   4) Save session + user login metadata.
// - RefreshAsync:
//   1) Optionally parse expired access token subject for consistency check.
//   2) Resolve active AuthSession by refresh-token hash.
//   3) Reject if session resolution fails or subject mismatch is detected.
//   4) Rotate tokens and update same session row (hash, expiry, last-seen).
// - LogoutAsync:
//   1) Return early if no refresh token cookie is present (anonymous/expired cookie).
//   2) Resolve the active AuthSession for this specific refresh token.
//   3) Revoke only that session row; TokenVersion is NOT incremented so other devices are unaffected.
// - ChangePasswordAsync:
//   Resolve the user for the caller's site (a missing or foreign row fails the result).
//   1) Validate current password.
//   2) Persist new password hash.
//   3) End every session and invalidate existing access tokens through the session-ending
//      password writer.
//
// Security intent:
// - No raw refresh token is persisted.
// - Refresh-token rotation is one-time-use per successful refresh.
// - Session revoke and TokenVersion are intentionally separate controls.
//
// TokenVersion explained:
// - JWTs are stateless: the server cannot revoke a live access token by deleting a record.
//   An attacker holding a stolen access token can use it until it naturally expires.
// - TokenVersion bridges that gap. The User row holds a monotonically incrementing integer.
//   Every issued JWT embeds the TokenVersion at the time of issuance. The authentication
//   middleware validates the claim on every request; if the token version in the JWT is
//   lower than the current User.TokenVersion the request is rejected immediately.
// - Validation happens in the same per-request database read that resolves the token's session, so both checks share one round trip.
// - Per-session revocation (RevokedUtc on AuthSession) stops future refresh calls and, because every access
//   token carries the session id it was issued for, also cancels that session's live access token.
// - TokenVersion remains the coarse control for events that must affect every device at once.
// - TokenVersion is therefore incremented by the session-ending password writer, which every
//   password write passes through and which also revokes every session for the user:
//     * ChangePasswordAsync       — credentials compromised, all devices must re-authenticate.
//     * Password reset completion — the reset the user performed to kill a suspected compromise.
//     * Invitation, re-sent invitation and sign-up completion — a credential is created or replaced.
//   It is deliberately NOT incremented on single-device logout; that path revokes only the
//   AuthSession row so other devices keep their access tokens and can refresh normally.
//
internal sealed class AuthService : IAuthService
{
    private const int RefreshTokenExpiryDays = 30;

    private readonly IJwtService _jwtService;
    private readonly IAuthSessionService _authSessionService;
    private readonly ISessionEndingPasswordWriter _sessionEndingPasswordWriter;
    private readonly IUserPasswordHasher _passwordHasher;
    private readonly IPersistableUserRepository _userRepository;
    private readonly IOtpRepository _otpRepository;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger _logger;

    public AuthService(IJwtService jwtService, IAuthSessionService authSessionService,
        ISessionEndingPasswordWriter sessionEndingPasswordWriter, IUserPasswordHasher passwordHasher,
        IPersistableUserRepository userRepository, IOtpRepository otpRepository, ITimeProvider timeProvider,
        ILogger<AuthService> logger)
    {
        _jwtService = jwtService.WhenNotNull();
        _authSessionService = authSessionService.WhenNotNull();
        _sessionEndingPasswordWriter = sessionEndingPasswordWriter.WhenNotNull();
        _passwordHasher = passwordHasher.WhenNotNull();
        _userRepository = userRepository.WhenNotNull();
        _otpRepository = otpRepository.WhenNotNull();
        _timeProvider = timeProvider.WhenNotNull();
        _logger = logger.WhenNotNull();
    }

    public async Task<EnrichedResult<LoginOutcome>> LoginAsync(string username, string password, LoginRequestContext context,
        CancellationToken cancellationToken)
    {
        _logger.LogCall(this, new { username });

        using (_userRepository.WithTracking())
        {
            // 1) Resolve the user and validate credentials/state.
            // Cross-tenant by design: sign-in resolves a username before a site is known.
            var user = await _userRepository.GetByUsernameAsync(username, cancellationToken);

            if (user is null)
            {
                return CreateAuthError<LoginOutcome>();
            }

            // A disabled account is answered exactly like an unknown one, so nothing about it is revealed.
            if (user.Status == UserStatus.Disabled)
            {
                return CreateAuthError<LoginOutcome>();
            }

            // An account with no password cannot be validated by one; the answer is worded for its state rather
            // than as a wrong password.
            if (user.PasswordHash is null)
            {
                return await CreatePasswordlessOutcomeAsync(user, cancellationToken);
            }

            if (!_passwordHasher.IsValidPasswordHash(user, password, user.PasswordHash))
            {
                return CreateAuthError<LoginOutcome>();
            }

            // Return pending approval status for users awaiting approval
            if (user.Status == UserStatus.Approval)
            {
                // Return no tokens to indicate no authentication, service layer will handle response
                return EnrichedResult.Success(new LoginOutcome(LoginOutcomeStatus.Approval, null));
            }

            // 2) Choose the session identifier up front, rather than letting the RowId value generator supply it,
            //    so the access token can carry it before the session row exists. An explicit RowId is respected.
            var sessionRowId = Guid.NewGuid();

            // 3) Issue a new access token + refresh token pair for this login, bound to that session.
            var authTokens = CreateUserAuthTokens(user, sessionRowId);

            var nowUtc = _timeProvider.GetUtcDateTimeNow();

            // 4) Stage a dedicated AuthSession for this login so refresh lifecycle is per-session. CreateSession
            //    only adds the row, so the single SaveAsync below commits it together with the login audit field.
            //    One SaveChanges is atomic on its own, which is why no explicit transaction is opened here: one
            //    would only become necessary if a second save were introduced in this method or inside
            //    CreateSession.
            _authSessionService.CreateSession(user, authTokens.RefreshToken, authTokens.RefreshTokenExpiryUtc, nowUtc, context, sessionRowId);

            // 5) Update login audit field and commit atomically with session creation.
            user.LastLoggedInUtc = nowUtc;

            await _userRepository.SaveAsync(cancellationToken);

            return EnrichedResult.Success(new LoginOutcome(LoginOutcomeStatus.Success, authTokens));
        }
    }

    public async Task<EnrichedResult<bool>> LogoutAsync(Guid userId, string? refreshToken, CancellationToken cancellationToken)
    {
        _logger.LogCall(this, new { userId });

        // No refresh token means no active session to revoke (e.g., anonymous or already expired cookie).
        if (refreshToken.IsNullOrEmpty())
        {
            return EnrichedResult.Success(false);
        }

        using (_userRepository.WithTracking())
        {
            var nowUtc = _timeProvider.GetUtcDateTimeNow();

            // 1) Resolve the active session for this refresh token only. Must be inside WithTracking so
            //    the entity is change-tracked and the revocation mutation is detected by SaveChangesAsync.
            var authSession = await _authSessionService.ResolveActiveSessionByRefreshTokenAsync(refreshToken!, nowUtc, cancellationToken);

            // Session not found (already revoked, expired, or token mismatch) - treat as a no-op.
            if (authSession is null)
            {
                return EnrichedResult.Success(false);
            }

            // 2) Revoke only this session row. TokenVersion is NOT incremented: other devices remain unaffected.
            _authSessionService.RevokeCurrentSession(authSession, nowUtc);

            await _userRepository.SaveAsync(cancellationToken);
        }

        return EnrichedResult.Success(true);
    }

    public async Task<EnrichedResult<AuthTokens?>> RefreshAsync(string? accessToken, string refreshToken, CancellationToken cancellationToken)
    {
        _logger.LogCall(this, new { refreshToken });

        Guid? accessTokenUserRowId = null;

        if (accessToken.IsNotNullOrEmpty())
        {
            // Optional guard: if an expired access token is present, extract subject for consistency checks.
            var principal = _jwtService.GetPrincipalFromExpiredToken(accessToken);

            var subject = principal.Claims.SingleOrDefault(claim => claim.Type == JwtRegisteredClaimNames.Sub);

            if (subject is null || !Guid.TryParse(subject.Value, out var userRowId))
            {
                return CreateAuthError<AuthTokens?>();
            }

            accessTokenUserRowId = userRowId;
        }

        using (_userRepository.WithTracking())
        {
            var nowUtc = _timeProvider.GetUtcDateTimeNow();

            // 1) Resolve active session by refresh-token hash (DB stores only hashes, not raw token values).
            var authSession = await _authSessionService.ResolveActiveSessionByRefreshTokenAsync(refreshToken, nowUtc, cancellationToken);

            if (authSession is null)
            {
                // Unknown refresh token or known session that is no longer active.
                return CreateAuthError<AuthTokens?>();
            }

            if (accessTokenUserRowId is not null && authSession.User.RowId != accessTokenUserRowId.Value)
            {
                // Prevent token-mix attacks where access-token subject and refresh-token session disagree.
                return CreateAuthError<AuthTokens?>();
            }

            // 2) Rotate tokens on every successful refresh.
            var authTokens = CreateUserAuthTokens(authSession.User, authSession.RowId);

            // 3) Persist new refresh-token hash/expiry and last-seen metadata for this same session row.
            _authSessionService.RotateRefreshToken(authSession, authTokens.RefreshToken, authTokens.RefreshTokenExpiryUtc, nowUtc);

            await _userRepository.SaveAsync(cancellationToken);

            return EnrichedResult.Success<AuthTokens?>(authTokens);
        }
    }

    public async Task<EnrichedResult<bool>> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        _logger.LogCall(this);

        using (_userRepository.WithTracking())
        {
            // 1) Load user and verify current password.
            var user = await _userRepository.GetForCurrentSiteAsync(userId, cancellationToken);

            if (user is null)
            {
                var userNotFoundError = ApiDetailErrorFactory.CreateEntityNotFoundError("The user does not exist");

                _logger.LogApiError(userNotFoundError);

                return EnrichedResult.Fail<bool>(userNotFoundError);
            }

            var isValidHash = _passwordHasher.IsValidPasswordHash(user, currentPassword, user.PasswordHash);

            if (!isValidHash)
            {
                var authError = ApiDetailErrorFactory.CreateAuthError("The current password is invalid");
                return EnrichedResult.Fail<bool>(authError);
            }

            // 2) Write new password hash.
            user.PasswordHash = _passwordHasher.GetHash(user, newPassword);

            // 3) End every session and invalidate all existing access tokens.
            await _sessionEndingPasswordWriter.EndSessionsAndMoveVersionAsync(user, cancellationToken);

            await _userRepository.SaveAsync(cancellationToken);
        }

        return EnrichedResult.Success(true);
    }

    private async Task<EnrichedResult<LoginOutcome>> CreatePasswordlessOutcomeAsync(UserEntity user, CancellationToken cancellationToken)
    {
        // A lapsed invitation is answered the same way whether the account has already moved to Expired or is still
        // Pending with no live link, so neither reads as a wrong password.
        if (user.Status == UserStatus.Expired)
        {
            return EnrichedResult.Success(new LoginOutcome(LoginOutcomeStatus.InvitationExpired, null));
        }

        if (user.Status == UserStatus.Pending)
        {
            var nowUtc = _timeProvider.GetUtcDateTimeNow();

            var activeInvitations = await _otpRepository
                .GetActiveRequestsForUsernameAsync(OtpReason.Invitation, user.Username, cancellationToken);

            var hasLiveInvitation = activeInvitations.Any(invitation => invitation.ExpiryUtc > nowUtc);

            var status = hasLiveInvitation ? LoginOutcomeStatus.InvitationLink : LoginOutcomeStatus.InvitationExpired;

            return EnrichedResult.Success(new LoginOutcome(status, null));
        }

        // An account with no password in any other state cannot be reached by a password.
        return CreateAuthError<LoginOutcome>();
    }

    private AuthTokens CreateUserAuthTokens(UserEntity user, Guid sessionRowId)
    {
        var accessToken = _jwtService.CreateAccessToken(user, sessionRowId);
        var refreshToken = GenerateRefreshToken();

        // Expire the refresh token at midnight in the user's local time zone to minimise risk of expiring mid-session
        var refreshTokenExpiry = _timeProvider
            .GetLocalDateNow()
            .AddDays(RefreshTokenExpiryDays)
            .ToDateTime(TimeOnly.MinValue)
            .ToUniversalTime(); // Stored as UTC in the database

        return new AuthTokens(accessToken, refreshToken, refreshTokenExpiry);
    }

    private static string GenerateRefreshToken()
    {
        var randomNumber = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);

        return Convert.ToBase64String(randomNumber);
    }

    private static EnrichedResult<T> CreateAuthError<T>()
    {
        // This also applies to attempting to refresh an access token with a refresh token that has expired,
        // and users that are disabled.
        var loginProblem = ApiDetailErrorFactory.CreateAuthError("Invalid username or password");

        return EnrichedResult.Fail<T>(loginProblem);
    }
}
