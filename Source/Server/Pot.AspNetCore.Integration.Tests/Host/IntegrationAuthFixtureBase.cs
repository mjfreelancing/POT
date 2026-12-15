using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pot.App.Concerns.Auth;
using Pot.AspNetCore.Integration.Tests.Host.Extensions;
using Pot.AspNetCore.Integration.Tests.Scenarios;
using Pot.Data;
using Pot.Data.Entities;
using Pot.Shared.Enumerations;
using Pot.TestUtils;
using Shouldly;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Pot.AspNetCore.Integration.Tests.Host;

/// <summary>
/// Adds the seeded-user and login helpers that fixtures needing an authenticated caller share.
/// </summary>
/// <remarks>
/// Kept separate from <see cref="IntegrationFixtureBase" />, which stays responsible for the container and host
/// lifecycle alone, so a fixture that never authenticates keeps deriving from it directly.
/// </remarks>
public abstract class IntegrationAuthFixtureBase : IntegrationFixtureBase, IScenarioHost
{
    /// <summary>
    /// A user seeded for a fixture, with the credentials needed to log in as them.
    /// </summary>
    /// <param name="UserRowId">The user's identifier.</param>
    /// <param name="Username">The username to log in with.</param>
    /// <param name="Password">The password to log in with.</param>
    protected sealed record SeededUser(Guid UserRowId, string Username, string Password);

    /// <summary>
    /// The tokens the login endpoint issues.
    /// </summary>
    /// <param name="AccessToken">The bearer token for subsequent requests.</param>
    /// <param name="RefreshToken">The refresh token the login endpoint sets as a cookie.</param>
    protected sealed record AuthTokens(string AccessToken, string RefreshToken);

    private sealed class LoginResponse
    {
        public string? Status { get; set; }

        public string? AccessToken { get; set; }
    }

    private const string LoginPath = "/api/auth/login";
    private const string LoginSuccessStatus = "Success";

    /// <summary>
    /// The response header the login endpoint sets its refresh token cookie in.
    /// </summary>
    protected const string SetCookieHeader = "Set-Cookie";

    /// <summary>
    /// The password given to every seeded user. The product's password rules are not what these fixtures exercise.
    /// </summary>
    protected const string SeededPassword = "Password123!";

    /// <summary>
    /// The <c>User-Agent</c> a seeded login is recorded against when the fixture does not care about device identity.
    /// </summary>
    protected const string DefaultUserAgent = "POT Integration Test Agent/1.0";

    /// <summary>
    /// The name of the refresh token cookie the login endpoint sets.
    /// </summary>
    protected const string RefreshTokenCookieName = "pot_refresh_token";

    private PlatformAdminApiWebApplicationFactory? _scenarioApproverFactory;
    private string? _scenarioApproverToken;

    /// <summary>
    /// Seeds a site and an enabled user with no role, for tests that only need a valid identity.
    /// </summary>
    /// <param name="purpose">A short label, unique within its fixture, used to build the username and site name.</param>
    /// <param name="displayName">The user's display name.</param>
    /// <returns>The seeded user and their login credentials.</returns>
    protected Task<SeededUser> CreateEnabledUserAsync(string purpose, string displayName)
    {
        return SeedUserAsync(purpose, displayName, assignAdminRole: false);
    }

    /// <summary>
    /// Seeds a site and an enabled user holding the Admin role, for tests that need permissions.
    /// </summary>
    /// <param name="purpose">A short label, unique within its fixture, used to build the username and site name.</param>
    /// <param name="displayName">The user's display name.</param>
    /// <returns>The seeded user and their login credentials.</returns>
    protected Task<SeededUser> CreateAdminUserAsync(string purpose, string displayName)
    {
        return SeedUserAsync(purpose, displayName, assignAdminRole: true);
    }

    /// <summary>
    /// Logs in as a seeded user and returns the tokens the login endpoint issues.
    /// </summary>
    /// <param name="user">The user to log in as.</param>
    /// <param name="userAgent">The <c>User-Agent</c> the login is recorded against.</param>
    /// <returns>The issued access and refresh tokens.</returns>
    protected async Task<AuthTokens> LoginAsync(SeededUser user, string userAgent = DefaultUserAgent)
    {
        // Cookie handling is off because the refresh token cookie carries directives the automatic
        // CookieContainer handler cannot parse, and these tests read the cookie from the response header instead.
        using var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, LoginPath)
        {
            Content = JsonContent.Create(new { user.Username, user.Password })
        };

        request.Headers.Add("User-Agent", userAgent);

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldNotBeNull();
        body.Status.ShouldBe(LoginSuccessStatus);
        body.AccessToken.ShouldNotBeNullOrWhiteSpace();

        return new AuthTokens(body.AccessToken!, ExtractRefreshToken(response));
    }

    /// <summary>
    /// Logs in as a seeded user and returns a client already carrying the bearer token.
    /// </summary>
    /// <param name="user">The user to log in as.</param>
    /// <param name="userAgent">The <c>User-Agent</c> the login is recorded against.</param>
    /// <returns>A client whose default authorization header is the issued bearer token.</returns>
    protected async Task<HttpClient> CreateAuthenticatedClientAsync(SeededUser user, string userAgent = DefaultUserAgent)
    {
        var tokens = await LoginAsync(user, userAgent);
        var client = CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        return client;
    }

    /// <summary>
    /// Reads the refresh token the login or refresh endpoint set as a cookie.
    /// </summary>
    /// <param name="response">The response whose <c>Set-Cookie</c> header carries the token.</param>
    /// <returns>The token value alone, without the cookie's other directives.</returns>
    protected static string ExtractRefreshToken(HttpResponseMessage response)
    {
        response.Headers.TryGetValues(SetCookieHeader, out var setCookieValues).ShouldBeTrue();

        var refreshTokenCookie = setCookieValues!
            .FirstOrDefault(cookie => cookie.StartsWith($"{RefreshTokenCookieName}=", StringComparison.Ordinal));

        refreshTokenCookie.ShouldNotBeNull();

        return refreshTokenCookie!
            .Split(';', 2, StringSplitOptions.TrimEntries)[0]
            .Split('=', 2)[1];
    }

    /// <summary>
    /// Sends a request to the current-user endpoint with the supplied bearer token.
    /// </summary>
    /// <param name="accessToken">The access token to present.</param>
    /// <returns>The response status, so a fixture can assert whether the token is still accepted.</returns>
    protected async Task<HttpStatusCode> GetCurrentUserAsync(string accessToken)
    {
        using var client = CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await client.GetAsync("/api/me", TestContext.Current.CancellationToken);

        return response.StatusCode;
    }

    /// <summary>
    /// Requests and completes a password reset for a seeded user, through the product's own routes.
    /// </summary>
    /// <param name="username">The seeded user's username.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    protected async Task CompletePasswordResetAsync(string username, CancellationToken cancellationToken)
    {
        using (var client = CreateClient())
        {
            using var response = await client.PostAsJsonAsync("/api/auth/password-reset/send", new { Username = username }, cancellationToken);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var (referenceCode, verificationCode) = await ReadResetCodesAsync(username, cancellationToken);
        var temporaryPassword = Emails.GetPasswordResetPassword($"{username}@example.com");

        using (var client = CreateClient())
        {
            var request = new
            {
                Username = username,
                ReferenceCode = referenceCode,
                VerificationCode = verificationCode
            };

            using var response = await client.PostAsJsonAsync("/api/auth/password-reset/verify", request, cancellationToken);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        temporaryPassword.ShouldNotBeNullOrWhiteSpace();
    }

    /// <summary>
    /// Seeds an enabled user into an existing site, so a fixture can place a caller and a target in the same site.
    /// </summary>
    /// <param name="siteRowId">The site to place the user in.</param>
    /// <param name="purpose">A short label, unique within its fixture, used to build the username.</param>
    /// <param name="displayName">The user's display name.</param>
    /// <param name="role">The role to grant the user, if any.</param>
    /// <param name="status">The user's status; enabled when not supplied.</param>
    /// <returns>The seeded user and their login credentials.</returns>
    protected async Task<SeededUser> CreateUserInSiteAsync(Guid siteRowId, string purpose, string displayName, Role? role = null, UserStatus? status = null)
    {
        using var scope = CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IUserPasswordHasher>();
        var uniqueValue = Guid.NewGuid().ToString("N");

        // Tracked, so adding the user inserts only the user rather than a second copy of the site.
        var site = await dbContext.Set<SiteEntity>()
            .AsTracking()
            .SingleAsync(entity => entity.RowId == siteRowId, TestContext.Current.CancellationToken);

        var username = $"{purpose}-{uniqueValue}";
        var user = EntityFactory.CreateUser(site, username, $"{username}@example.com", displayName);

        user.PasswordHash = passwordHasher.GetHash(user, SeededPassword);

        if (status is not null)
        {
            user.Status = status;
        }

        dbContext.Add(user);

        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        if (role is not null)
        {
            // The roles and their permission sets are seeded by the AddRolesAndPermissions migration, so the role
            // is attached rather than added - adding it through the user graph would insert a duplicate role.
            var roleEntity = await dbContext.Set<RoleEntity>()
                .AsNoTracking()
                .SingleAsync(entity => entity.Name == role, TestContext.Current.CancellationToken);

            dbContext.Attach(roleEntity);
            user.Roles.Add(roleEntity);

            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        return new SeededUser(user.RowId, username, SeededPassword);
    }

    /// <summary>
    /// Provisions a declared scenario through the product's routes.
    /// </summary>
    /// <param name="definition">The scenario to provision.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The provisioned tenant and its people.</returns>
    /// <exception cref="ScenarioProvisioningException">A step could not be completed.</exception>
    protected Task<ProvisionedScenario> ProvisionScenarioAsync(ScenarioDefinition definition, CancellationToken cancellationToken)
    {
        var provisioner = new ScenarioProvisioner(this);

        return provisioner.ProvisionAsync(definition, cancellationToken);
    }

    /// <summary>
    /// Provides a client that the host treats as a platform administrator, which is what deciding an approval
    /// requires.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A client whose requests are authorized to decide approvals.</returns>
    /// <remarks>
    /// The nomination lives in the host's configuration, so the approving client is served by a host of its own.
    /// The fixture keeps that host and the token, because provisioning many scenarios would otherwise sign the
    /// approver in again each time.
    /// </remarks>
    protected virtual async Task<HttpClient> CreatePlatformApproverClientAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_scenarioApproverFactory is null || _scenarioApproverToken is null)
        {
            var approver = await CreateAdminUserAsync("scenario-approver", "Scenario Approver");
            var tokens = await LoginAsync(approver);

            _scenarioApproverFactory = TrackForDisposal(new PlatformAdminApiWebApplicationFactory(DbHost, DbPort, approver.UserRowId));
            _scenarioApproverToken = tokens.AccessToken;
        }

        var client = _scenarioApproverFactory.CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _scenarioApproverToken);

        return client;
    }

    CapturingEmailWriter IScenarioHost.Emails
    {
        get
        {
            return Emails;
        }
    }

    HttpClient IScenarioHost.CreateAnonymousClient()
    {
        return CreateClient();
    }

    IServiceScope IScenarioHost.CreateDataScope()
    {
        return CreateScope();
    }

    async Task<HttpClient> IScenarioHost.CreatePlatformApproverClientAsync(CancellationToken cancellationToken)
    {
        return await CreatePlatformApproverClientAsync(cancellationToken);
    }

    private async Task<(string ReferenceCode, string VerificationCode)> ReadResetCodesAsync(string username,
        CancellationToken cancellationToken)
    {
        using var scope = CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();

        var otp = await dbContext.Set<OneTimePasswordEntity>()
            .AsNoTracking()
            .Where(entity => entity.Username == username && entity.Reason == OtpReason.PasswordReset)
            .OrderByDescending(entity => entity.CreatedUtc)
            .FirstOrDefaultAsync(cancellationToken);

        otp.ShouldNotBeNull();

        return (otp.RefCode, otp.OtpCode);
    }

    private async Task<SeededUser> SeedUserAsync(string purpose, string displayName, bool assignAdminRole)
    {
        using var scope = CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<PotDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IUserPasswordHasher>();
        var uniqueValue = Guid.NewGuid().ToString("N");
        var site = EntityFactory.CreateSite(name: $"{purpose} Site {uniqueValue}");
        var username = $"{purpose}-{uniqueValue}";

        var user = EntityFactory.CreateUser(site, username, $"{username}@example.com", displayName);

        user.PasswordHash = passwordHasher.GetHash(user, SeededPassword);

        dbContext.Add(site);
        dbContext.Add(user);

        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        if (assignAdminRole)
        {
            // The Admin role and its permission set are seeded by the AddRolesAndPermissions migration, so it is
            // attached rather than added - adding it through the user graph would insert a duplicate role.
            var adminRole = await dbContext.Set<RoleEntity>()
                .AsNoTracking()
                .SingleAsync(role => role.Name == Role.Admin, TestContext.Current.CancellationToken);

            dbContext.Attach(adminRole);
            user.Roles.Add(adminRole);

            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        return new SeededUser(user.RowId, username, SeededPassword);
    }
}
