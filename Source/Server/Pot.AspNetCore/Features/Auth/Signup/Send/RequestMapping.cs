using Pot.App.Features.Auth.Signup.Request.Models;

namespace Pot.AspNetCore.Features.Auth.Signup.Send;

internal static class RequestMapping
{
    public static Input MapToInput(this Request request, string correlationId, string clientUrl)
    {
        return new Input
        {
            Username = request.Username.Trim(),
            Email = request.Email.Trim(),
            CorrelationId = correlationId,
            ClientUrl = clientUrl
        };
    }
}
