using AllOverIt.Logging.Extensions;
using Microsoft.AspNetCore.Http.HttpResults;
using Pot.AspNetCore.Concerns.Auth.Configuration;
using Pot.AspNetCore.Concerns.Auth.Models;
using Pot.AspNetCore.Concerns.Auth.Services;
using Pot.AspNetCore.Concerns.Validation;
using Pot.AspNetCore.Extensions;

namespace Pot.AspNetCore.Features.Auth.Login;

internal sealed class Handler
{
    public static async Task<Results<Ok<Response>, ProblemHttpResult>> Invoke(Request request, HttpContext httpContext,
        IAuthService authService, AuthenticationOptions authOptions, IProblemDetailsInspector problemDetailsInspector,
        ILogger<Handler> logger, CancellationToken cancellationToken)
    {
        logger.LogCall(null, new { request.Username });

        var problemDetails = problemDetailsInspector.Validate(request);

        if (problemDetails.IsProblem())
        {
            return TypedResults.Problem(problemDetails);
        }

        var loginContext = new LoginRequestContext(
            UserAgent: httpContext.Request.Headers.UserAgent.ToString(),
            IpAddress: httpContext.Connection.RemoteIpAddress?.ToString());

        var authResult = await authService.LoginAsync(request.Username.Trim(), request.Password, loginContext, cancellationToken);

        if (!authResult.IsSuccess)
        {
            // Authentication failed - bad credentials
            return TypedResults.Problem(authResult.Error!.ToProblemDetails());
        }

        var outcome = authResult.Value!;

        if (outcome.Status == LoginOutcomeStatus.Approval)
        {
            // Successful credential validation but account pending approval
            return Response.Approval("Your account is pending approval. You'll receive an email when your account is activated.");
        }

        if (outcome.Status == LoginOutcomeStatus.InvitationLink)
        {
            // The account has no password and a live invitation points at its link.
            return Response.InvitationLink("This account has no password yet. Use the link from your invitation email to choose your password and sign in.");
        }

        if (outcome.Status == LoginOutcomeStatus.InvitationExpired)
        {
            // The account has no password and its invitation has lapsed.
            return Response.InvitationExpired("Your invitation has lapsed. Ask the person who invited you to send a new invitation.");
        }

        var authTokens = outcome.Tokens!;

        // Successful login - set refresh token as HTTP-only cookie
        RefreshTokenHelper.SetCookie(httpContext, authTokens.RefreshToken, authOptions);

        // RefreshToken is set as HTTP-only cookie, not in response body
        return Response.Success(authTokens.AccessToken);
    }
}
