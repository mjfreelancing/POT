using Microsoft.AspNetCore.Http.HttpResults;

namespace Pot.AspNetCore.Features.Auth.PasswordReset.Send;

/// <summary>Describes the result of sending a password-reset message.</summary>
public sealed class Response
{
    /// <summary>Creates a response acknowledging the password-reset request.</summary>
    public static Ok<Response> Ok()
    {
        return TypedResults.Ok(new Response());
    }
}
