using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pot.AspNetCore.Integration.Tests.Host;
using Pot.Data;
using Pot.Data.Entities;
using Shouldly;
using System.Net;
using System.Net.Http.Json;

namespace Pot.AspNetCore.Integration.Tests.Features.Auth;

public class PasswordResetFixture : IntegrationAuthFixtureBase
{
    [Fact]
    public async Task Should_End_Every_Session_When_A_Reset_Completes()
    {
        var user = await CreateEnabledUserAsync("reset", "Reset User");
        var loginResult = await LoginAsync(user);
        var sessionBeforeReset = (await GetAuthSessionsAsync(user.UserRowId)).Single();

        await CompletePasswordResetAsync(user.Username, TestContext.Current.CancellationToken);

        var refreshStatus = await RefreshAsync(loginResult.AccessToken!, loginResult.RefreshToken!);

        refreshStatus.ShouldBe(HttpStatusCode.Unauthorized);

        var sessionsAfterReset = await GetAuthSessionsAsync(user.UserRowId);

        // The claim ends the pre-reset session and then signs the person in, which starts a fresh one.
        sessionsAfterReset.Count.ShouldBe(2);

        var sessionBefore = sessionsAfterReset.Single(session => session.RowId == sessionBeforeReset.RowId);
        sessionBefore.RevokedUtc.ShouldNotBeNull();

        var sessionAfter = sessionsAfterReset.Single(session => session.RowId != sessionBeforeReset.RowId);
        sessionAfter.RevokedUtc.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Sign_In_When_A_Reset_Completes()
    {
        var user = await CreateEnabledUserAsync("reset-signin", "Reset Signin User");
        var loginResult = await LoginAsync(user);

        var newAccessToken = await CompletePasswordResetAsync(user.Username, TestContext.Current.CancellationToken);

        (await GetCurrentUserAsync(newAccessToken)).ShouldBe(HttpStatusCode.OK);
        (await GetCurrentUserAsync(loginResult.AccessToken!)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_Keep_The_Current_Password_Valid_Until_The_Reset_Is_Claimed()
    {
        var user = await CreateEnabledUserAsync("reset-pending", "Reset Pending User");
        var loginResult = await LoginAsync(user);

        await RequestPasswordResetAsync(user.Username);

        // The reset has been requested but not claimed, so the old credential and session still work.
        (await RefreshAsync(loginResult.AccessToken!, loginResult.RefreshToken!)).ShouldBe(HttpStatusCode.OK);

        var secondLogin = await LoginAsync(user);

        secondLogin.AccessToken.ShouldNotBeNullOrWhiteSpace();
    }

    private async Task RequestPasswordResetAsync(string username)
    {
        using var client = CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/auth/password-reset/send",
            new { Username = username },
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<HttpStatusCode> RefreshAsync(string accessToken, string refreshToken)
    {
        using var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Add("Authorization", $"Bearer {accessToken}");
        request.Headers.Add("Cookie", $"{RefreshTokenCookieName}={refreshToken}");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        return response.StatusCode;
    }

    private async Task<List<AuthSessionEntity>> GetAuthSessionsAsync(Guid userRowId)
    {
        using var scope = CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();

        return await dbContext.Set<AuthSessionEntity>()
            .Include(authSession => authSession.User)
            .Where(authSession => authSession.User.RowId == userRowId)
            .ToListAsync(TestContext.Current.CancellationToken);
    }
}
