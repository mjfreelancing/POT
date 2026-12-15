using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pot.AspNetCore.Integration.Tests.Host;
using Pot.Data;
using Pot.Data.Entities;
using Shouldly;
using System.Net;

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

        var sessionAfterReset = (await GetAuthSessionsAsync(user.UserRowId)).Single();

        sessionAfterReset.RowId.ShouldBe(sessionBeforeReset.RowId);
        sessionAfterReset.RevokedUtc.ShouldNotBeNull();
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
