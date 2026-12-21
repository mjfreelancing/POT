using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pot.AspNetCore.Integration.Tests.Host;
using Pot.AspNetCore.Integration.Tests.Host.Extensions;
using Pot.Data;
using Pot.Data.Entities;
using Pot.Shared.Enumerations;
using Shouldly;
using System.Net;
using System.Net.Http.Json;

namespace Pot.AspNetCore.Integration.Tests.Features.Auth;

public class LoginFixture : IntegrationAuthFixtureBase
{
    private sealed class LoginResult
    {
        public string? Status { get; set; }

        public string? AccessToken { get; set; }

        public string? Message { get; set; }
    }

    private sealed class RoleOption
    {
        public Guid RowId { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Fact]
    public async Task Should_Create_AuthSession_And_Set_RefreshToken_Cookie_When_Posting_Login_Endpoint()
    {
        var user = await CreateEnabledUserAsync("login", "Login User");

        // Disable automatic cookie handling. The refresh token cookie uses HTTP-only and other directives that
        // cause CookieContainerHandler to fail parsing Set-Cookie. This is safe because this test manually extracts
        // the cookie value from the response header (doesn't rely on automatic cookie management for subsequent requests).
        var clientOptions = new WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        };

        using var client = CreateClient(clientOptions);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { user.Username, user.Password })
        };

        request.Headers.Add("User-Agent", "POT Integration Test Agent/1.0");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var setCookieValues = response.ShouldHaveHeaderValues(SetCookieHeader);

        var refreshTokenCookie = setCookieValues
            .FirstOrDefault(value => value.StartsWith($"{RefreshTokenCookieName}=", StringComparison.Ordinal));

        refreshTokenCookie.ShouldNotBeNull();

        var refreshToken = refreshTokenCookie!
            .Split(';', 2, StringSplitOptions.TrimEntries)[0]
            .Split('=', 2)[1];

        refreshToken.ShouldNotBeNullOrWhiteSpace();

        var authSession = await GetAuthSessionAsync(user.UserRowId);

        authSession.RefreshTokenHash.ShouldNotBe(refreshToken);
        authSession.RefreshTokenHash.ShouldNotBeNullOrWhiteSpace();
        authSession.UserAgent.ShouldBe("POT Integration Test Agent/1.0");
    }

    [Fact]
    public async Task Should_Point_A_Passwordless_Pending_User_At_Their_Invitation_Link()
    {
        var caller = await CreateAdminUserAsync("login-invite-caller", "Login Invite Caller");

        using var adminClient = await CreateAuthenticatedClientAsync(caller);

        var username = $"login-invite-{Guid.NewGuid():N}";

        await InviteUserAsync(adminClient, username);

        var (statusCode, body) = await AttemptLoginAsync(username, "Password123!");

        statusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldNotBeNull();
        body.Status.ShouldBe("InvitationLink");
        body.AccessToken.ShouldBeNull();
        body.Message.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Should_Say_The_Invitation_Lapsed_When_A_Passwordless_Pending_User_Has_No_Invitation()
    {
        var user = await CreatePasswordlessUserAsync("login-lapsed-pending", UserStatus.Pending);

        var (statusCode, body) = await AttemptLoginAsync(user.Username, user.Password);

        statusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldNotBeNull();
        body.Status.ShouldBe("InvitationExpired");
        body.AccessToken.ShouldBeNull();
        body.Message.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Should_Say_The_Invitation_Lapsed_When_A_Passwordless_Expired_User_Signs_In()
    {
        var user = await CreatePasswordlessUserAsync("login-lapsed-expired", UserStatus.Expired);

        var (statusCode, body) = await AttemptLoginAsync(user.Username, user.Password);

        statusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldNotBeNull();
        body.Status.ShouldBe("InvitationExpired");
        body.AccessToken.ShouldBeNull();
        body.Message.ShouldNotBeNullOrWhiteSpace();
    }

    private async Task<(HttpStatusCode StatusCode, LoginResult? Body)> AttemptLoginAsync(string username, string password)
    {
        using var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { Username = username, Password = password })
        };

        request.Headers.Add("User-Agent", "POT Integration Test Agent/1.0");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        var body = await response.Content.ReadFromJsonAsync<LoginResult>(TestContext.Current.CancellationToken);

        return (response.StatusCode, body);
    }

    private async Task InviteUserAsync(HttpClient adminClient, string username)
    {
        var roles = await adminClient.GetFromJsonAsync<RoleOption[]>("/api/roles", TestContext.Current.CancellationToken);

        var viewerRoleId = roles!.Single(role => role.Name == Role.Viewer.Name).RowId;

        var request = new
        {
            Username = username,
            Email = $"{username}@example.com",
            RoleIds = new[] { viewerRoleId }
        };

        using var response = await adminClient.PostAsJsonAsync("/api/users/invite", request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<SeededUser> CreatePasswordlessUserAsync(string purpose, UserStatus status)
    {
        using var scope = CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();

        var site = new SiteEntity
        {
            RowId = Guid.NewGuid(),
            Name = $"{purpose}-site-{Guid.NewGuid():N}"
        };

        var username = $"{purpose}-{Guid.NewGuid():N}";

        var user = new UserEntity
        {
            RowId = Guid.NewGuid(),
            Username = username,
            Email = $"{username}@example.com",
            DisplayName = purpose,
            Status = status,
            PasswordHash = null,
            Site = site
        };

        dbContext.Add(user);

        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        return new SeededUser(user.RowId, username, SeededPassword);
    }

    private async Task<AuthSessionEntity> GetAuthSessionAsync(Guid userRowId)
    {
        using var scope = CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();

        return await dbContext.Set<AuthSessionEntity>()
            .Include(authSession => authSession.User)
            .SingleAsync(authSession => authSession.User.RowId == userRowId);
    }
}