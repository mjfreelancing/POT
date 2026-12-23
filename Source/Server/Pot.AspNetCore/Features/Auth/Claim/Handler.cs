using AllOverIt.Logging.Extensions;
using Microsoft.AspNetCore.Http.HttpResults;
using Pot.App.Errors;
using Pot.App.Features.Auth.Claim;
using Pot.App.Features.Auth.Claim.Models;
using Pot.AspNetCore.Concerns.Auth.Configuration;
using Pot.AspNetCore.Concerns.Auth.Models;
using Pot.AspNetCore.Concerns.Auth.Services;
using Pot.AspNetCore.Concerns.Client.Configuration;
using Pot.AspNetCore.Concerns.Validation;
using Pot.AspNetCore.Extensions;

namespace Pot.AspNetCore.Features.Auth.Claim;

internal sealed class Handler
{
    public static async Task<Results<Ok<Response>, ProblemHttpResult>> Invoke(Request request, HttpContext httpContext,
        IClaimCredentialLinkService claimCredentialLinkService, IAuthService authService, PlatformAdminOptions platformAdminOptions,
        ClientOptions clientOptions, AuthenticationOptions authOptions, IProblemDetailsInspector problemDetailsInspector,
        ILogger<Handler> logger, CancellationToken cancellationToken)
    {
        // The token is a credential, so it is deliberately absent from the log call.
        logger.LogCall(null);

        var problemDetails = problemDetailsInspector.Validate(request);

        if (problemDetails.IsProblem())
        {
            // Don't give any clues to bad actors
            var authProblem = ApiDetailErrorFactory.CreateAuthError("Invalid Request");
            return TypedResults.Problem(authProblem.ToProblemDetails());
        }

        var input = request.MapToInput(platformAdminOptions.GetUserRowIds(), clientOptions.GetPublicUrl());

        var output = await claimCredentialLinkService.ClaimAsync(input, cancellationToken);

        if (!output.IsSuccess)
        {
            return TypedResults.Problem(output.Error!.ToProblemDetails());
        }

        string? accessToken = null;

        if (output.Value!.Status == OutputStatus.Success && output.Value.SignsIn)
        {
            // A reset or invitation claim signs the person in. The claim has already set the password and moved
            // the token version, so this sign-in starts the fresh session under the new version.
            var loginContext = new LoginRequestContext(
                UserAgent: httpContext.Request.Headers.UserAgent.ToString(),
                IpAddress: httpContext.Connection.RemoteIpAddress?.ToString());

            var authResult = await authService.LoginAsync(output.Value.Username!, request.Password, loginContext, cancellationToken);

            if (!authResult.IsSuccess)
            {
                return TypedResults.Problem(authResult.Error!.ToProblemDetails());
            }

            var authTokens = authResult.Value!.Tokens;

            if (authTokens is null)
            {
                // A reset or invitation claim sets the password, so sign-in always succeeds; no token pair means
                // the outcome cannot be used, which is an unexpected state rather than a claim failure.
                var signInError = ApiDetailErrorFactory.CreateAuthError("Invalid Request");
                return TypedResults.Problem(signInError.ToProblemDetails());
            }

            RefreshTokenHelper.SetCookie(httpContext, authTokens.RefreshToken, authOptions);

            accessToken = authTokens.AccessToken;
        }

        return Response.Ok(output.Value, accessToken);
    }
}
