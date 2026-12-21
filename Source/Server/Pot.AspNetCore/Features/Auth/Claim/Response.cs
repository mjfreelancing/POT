using AllOverIt.Assertion;
using Microsoft.AspNetCore.Http.HttpResults;
using Pot.App.Features.Auth.Claim.Models;

namespace Pot.AspNetCore.Features.Auth.Claim;

/// <summary>Describes the result of claiming a credential link.</summary>
public sealed class Response
{
    /// <summary>Gets the outcome of the claim.</summary>
    public string Status { get; init; }

    /// <summary>Gets an explanation of the claim outcome, when provided.</summary>
    public string? Message { get; init; }

    /// <summary>Gets the number of minutes to wait before retrying, when applicable.</summary>
    public int? RetryMinutes { get; init; }

    /// <summary>Gets the access token issued when the claim signs the person in.</summary>
    public string? AccessToken { get; init; }

    /// <summary>Creates a response from the claim result.</summary>
    /// <param name="output">The result returned by the claim operation.</param>
    /// <param name="accessToken">The access token issued when the claim signs the person in.</param>
    public static Ok<Response> Ok(Output output, string? accessToken)
    {
        return TypedResults.Ok(new Response(output, accessToken));
    }

    private Response(Output output, string? accessToken)
    {
        _ = output.WhenNotNull();

        Status = output.Status.Name;
        Message = output.Message;
        RetryMinutes = output.RetryMinutes;
        AccessToken = accessToken;
    }
}
