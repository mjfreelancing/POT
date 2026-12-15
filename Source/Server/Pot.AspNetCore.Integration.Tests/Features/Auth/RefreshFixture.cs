using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pot.AspNetCore.Concerns.Auth;
using Pot.AspNetCore.Integration.Tests.Host;
using Pot.Data;
using Pot.Data.Entities;
using Shouldly;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;

namespace Pot.AspNetCore.Integration.Tests.Features.Auth;

public class RefreshFixture : IntegrationAuthFixtureBase
{
    private sealed class RefreshResponse
    {
        public string? AccessToken { get; set; }
    }

    private sealed record AuthResponse(HttpStatusCode StatusCode, string? AccessToken, string? RefreshToken);

    private sealed record ProblemBody(string Type, string Title, int Status, string Detail);

    [Fact]
    public async Task Should_Rotate_RefreshToken_And_Update_LastSeenUtc_On_Same_Session_When_Posting_Refresh_Endpoint()
    {
        var user = await CreateEnabledUserAsync("refresh", "Refresh User");
        var loginResult = await LoginAsync(user, "POT Refresh Test Agent/1.0");
        var session = (await GetAuthSessionsAsync(user.UserRowId)).Single();
        var originalSessionRowId = session.RowId;
        var originalRefreshTokenHash = session.RefreshTokenHash;
        var previousLastSeenUtc = session.LastSeenUtc ?? session.CreatedUtc;
        var forcedLastSeenUtc = previousLastSeenUtc.AddMinutes(-5);

        await UpdateAuthSessionAsync(originalSessionRowId, authSession =>
        {
            authSession.LastSeenUtc = forcedLastSeenUtc;
        });

        var refreshResult = await RefreshAsync(loginResult.AccessToken!, loginResult.RefreshToken!);

        refreshResult.StatusCode.ShouldBe(HttpStatusCode.OK);
        refreshResult.AccessToken.ShouldNotBeNullOrWhiteSpace();
        refreshResult.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        refreshResult.RefreshToken.ShouldNotBe(loginResult.RefreshToken);

        var refreshedSession = (await GetAuthSessionsAsync(user.UserRowId)).Single();

        refreshedSession.RowId.ShouldBe(originalSessionRowId);
        refreshedSession.RefreshTokenHash.ShouldNotBe(originalRefreshTokenHash);
        refreshedSession.RefreshTokenHash.ShouldNotBe(refreshResult.RefreshToken);
        refreshedSession.LastSeenUtc.ShouldNotBeNull();
        refreshedSession.LastSeenUtc.Value.ShouldBeGreaterThan(forcedLastSeenUtc);

        var refreshedTokenStatus = await GetCurrentUserAsync(refreshResult.AccessToken!);

        refreshedTokenStatus.ShouldBe(HttpStatusCode.OK);

        var staleRefreshAttempt = await RefreshAsync(refreshResult.AccessToken!, loginResult.RefreshToken!);

        staleRefreshAttempt.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_Keep_Second_Session_Active_When_First_Session_Is_Refreshed()
    {
        var user = await CreateEnabledUserAsync("refresh", "Refresh User");
        var deviceA = await LoginAsync(user, "POT Device A/1.0");
        var deviceB = await LoginAsync(user, "POT Device B/1.0");
        var sessionsBeforeRefresh = await GetAuthSessionsAsync(user.UserRowId);
        var deviceASessionBeforeRefresh = sessionsBeforeRefresh.Single(authSession => authSession.UserAgent == "POT Device A/1.0");
        var deviceBSessionBeforeRefresh = sessionsBeforeRefresh.Single(authSession => authSession.UserAgent == "POT Device B/1.0");

        var deviceARefresh = await RefreshAsync(deviceA.AccessToken!, deviceA.RefreshToken!);

        deviceARefresh.StatusCode.ShouldBe(HttpStatusCode.OK);

        var sessionsAfterRefresh = await GetAuthSessionsAsync(user.UserRowId);
        var deviceASessionAfterRefresh = sessionsAfterRefresh.Single(authSession => authSession.UserAgent == "POT Device A/1.0");
        var deviceBSessionAfterRefresh = sessionsAfterRefresh.Single(authSession => authSession.UserAgent == "POT Device B/1.0");

        sessionsAfterRefresh.Count.ShouldBe(2);
        deviceASessionAfterRefresh.RowId.ShouldBe(deviceASessionBeforeRefresh.RowId);
        deviceASessionAfterRefresh.RefreshTokenHash.ShouldNotBe(deviceASessionBeforeRefresh.RefreshTokenHash);
        deviceBSessionAfterRefresh.RowId.ShouldBe(deviceBSessionBeforeRefresh.RowId);
        deviceBSessionAfterRefresh.RefreshTokenHash.ShouldBe(deviceBSessionBeforeRefresh.RefreshTokenHash);

        var deviceBRefresh = await RefreshAsync(deviceB.AccessToken!, deviceB.RefreshToken!);

        deviceBRefresh.StatusCode.ShouldBe(HttpStatusCode.OK);
        deviceBRefresh.RefreshToken.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Should_Reject_Refresh_When_Session_Has_Been_Revoked()
    {
        var user = await CreateEnabledUserAsync("refresh", "Refresh User");
        var loginResult = await LoginAsync(user, "POT Revoked Session Agent/1.0");
        var session = (await GetAuthSessionsAsync(user.UserRowId)).Single();

        await UpdateAuthSessionAsync(session.RowId, authSession =>
        {
            authSession.RevokedUtc = DateTime.UtcNow;
        });

        var refreshResult = await RefreshAsync(loginResult.AccessToken!, loginResult.RefreshToken!);

        refreshResult.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_Reject_Refresh_When_Session_Has_Expired()
    {
        var user = await CreateEnabledUserAsync("refresh", "Refresh User");
        var loginResult = await LoginAsync(user, "POT Expired Session Agent/1.0");
        var session = (await GetAuthSessionsAsync(user.UserRowId)).Single();

        await UpdateAuthSessionAsync(session.RowId, authSession =>
        {
            authSession.ExpiresUtc = DateTime.UtcNow.AddMinutes(-1);
        });

        var refreshResult = await RefreshAsync(loginResult.AccessToken!, loginResult.RefreshToken!);

        refreshResult.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_Refuse_A_Refresh_For_An_Overtaken_Session_Version_With_The_Same_Body_As_Revocation()
    {
        var revokedUser = await CreateEnabledUserAsync("refresh-revoked", "Revoked User");
        var revokedLogin = await LoginAsync(revokedUser, "POT Revoked Session Agent/1.0");
        var revokedSession = (await GetAuthSessionsAsync(revokedUser.UserRowId)).Single();

        await UpdateAuthSessionAsync(revokedSession.RowId, authSession => authSession.RevokedUtc = DateTime.UtcNow);

        var revokedBody = await RefreshBodyAsync(revokedLogin.AccessToken!, revokedLogin.RefreshToken!);

        var overtakenUser = await CreateEnabledUserAsync("refresh-overtaken", "Overtaken User");
        var overtakenLogin = await LoginAsync(overtakenUser, "POT Overtaken Session Agent/1.0");
        var overtakenSession = (await GetAuthSessionsAsync(overtakenUser.UserRowId)).Single();

        await UpdateUserTokenVersionAsync(overtakenUser.UserRowId, overtakenSession.TokenVersion + 1);

        var overtakenBody = await RefreshBodyAsync(overtakenLogin.AccessToken!, overtakenLogin.RefreshToken!);

        overtakenBody.ShouldBe(revokedBody);
    }

    [Fact]
    public async Task Should_Accept_A_Session_Recorded_At_The_Users_Current_Version()
    {
        var user = await CreateEnabledUserAsync("refresh", "Refresh User");
        var loginResult = await LoginAsync(user, "POT Current Version Agent/1.0");

        var refreshResult = await RefreshAsync(loginResult.AccessToken!, loginResult.RefreshToken!);

        refreshResult.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Should_Keep_The_Session_Row_Id_When_The_Token_Is_Refreshed()
    {
        var user = await CreateEnabledUserAsync("refresh", "Refresh User");
        var loginResult = await LoginAsync(user, "POT Refresh Test Agent/1.0");
        var session = (await GetAuthSessionsAsync(user.UserRowId)).Single();

        var refreshResult = await RefreshAsync(loginResult.AccessToken!, loginResult.RefreshToken!);

        refreshResult.StatusCode.ShouldBe(HttpStatusCode.OK);

        // The rotated token must stay bound to the same session, otherwise the session that was just
        // refreshed could no longer be revoked through the token it issued.
        ReadSessionRowId(loginResult.AccessToken!).ShouldBe(session.RowId);
        ReadSessionRowId(refreshResult.AccessToken!).ShouldBe(session.RowId);
    }

    private static Guid ReadSessionRowId(string accessToken)
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        var sessionIdClaim = token.Claims.SingleOrDefault(claim => claim.Type == PotClaimTypes.SessionId);

        sessionIdClaim.ShouldNotBeNull();

        return Guid.Parse(sessionIdClaim.Value);
    }

    private async Task<AuthResponse> RefreshAsync(string accessToken, string refreshToken)
    {        using var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Add("Authorization", $"Bearer {accessToken}");
        request.Headers.Add("Cookie", $"{RefreshTokenCookieName}={refreshToken}");

        var response = await client.SendAsync(request);
        var responseBody = response.StatusCode == HttpStatusCode.OK
            ? await response.Content.ReadFromJsonAsync<RefreshResponse>()
            : null;

        var rotatedRefreshToken = response.StatusCode == HttpStatusCode.OK
            ? ExtractRefreshToken(response)
            : null;

        return new AuthResponse(response.StatusCode, responseBody?.AccessToken, rotatedRefreshToken);
    }

    private async Task<List<AuthSessionEntity>> GetAuthSessionsAsync(Guid userRowId)
    {
        using var scope = CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();

        return await dbContext.Set<AuthSessionEntity>()
            .Include(authSession => authSession.User)
            .Where(authSession => authSession.User.RowId == userRowId)
            .OrderBy(authSession => authSession.UserAgent)
            .ToListAsync();
    }

    private async Task UpdateAuthSessionAsync(Guid sessionRowId, Action<AuthSessionEntity> update)
    {
        using var scope = CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();
        var authSession = await dbContext.Set<AuthSessionEntity>()
            .AsTracking()
            .SingleAsync(session => session.RowId == sessionRowId);

        update(authSession);

        await dbContext.SaveChangesAsync();
    }

    private async Task<ProblemBody> RefreshBodyAsync(string accessToken, string refreshToken)
    {
        using var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Add("Authorization", $"Bearer {accessToken}");
        request.Headers.Add("Cookie", $"{RefreshTokenCookieName}={refreshToken}");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var body = await response.Content.ReadFromJsonAsync<ProblemBody>(TestContext.Current.CancellationToken);

        body.ShouldNotBeNull();

        return body;
    }

    private async Task UpdateUserTokenVersionAsync(Guid userRowId, int tokenVersion)
    {
        using var scope = CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();
        var user = await dbContext.Set<UserEntity>()
            .AsTracking()
            .SingleAsync(entity => entity.RowId == userRowId, TestContext.Current.CancellationToken);

        user.TokenVersion = tokenVersion;

        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
