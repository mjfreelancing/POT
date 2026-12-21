using AllOverIt.Logging.Extensions;
using Microsoft.AspNetCore.Http.HttpResults;
using Pot.App.Errors;
using Pot.App.Features.Auth.Claim;
using Pot.AspNetCore.Concerns.Auth.Configuration;
using Pot.AspNetCore.Concerns.Validation;
using Pot.AspNetCore.Extensions;

namespace Pot.AspNetCore.Features.Auth.Claim;

internal sealed class Handler
{
    public static async Task<Results<Ok<Response>, ProblemHttpResult>> Invoke(Request request,
        IClaimCredentialLinkService claimCredentialLinkService, PlatformAdminOptions platformAdminOptions,
        IProblemDetailsInspector problemDetailsInspector, ILogger<Handler> logger, CancellationToken cancellationToken)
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

        var input = request.MapToInput(platformAdminOptions.GetUserRowIds());

        var output = await claimCredentialLinkService.ClaimAsync(input, cancellationToken);

        return output.IsSuccess
            ? Response.Ok(output.Value!)
            : TypedResults.Problem(output.Error!.ToProblemDetails());
    }
}
