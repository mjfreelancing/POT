using Pot.App.Features.Auth.PasswordReset.Request.Models;

namespace Pot.AspNetCore.Features.Auth.PasswordReset.Send;

internal static class RequestMapping
{
    public static Input MapToInput(this Request request, string correlationId, string clientUrl)
    {
        return new Input
        {
            Username = request.Username.Trim(),
            CorrelationId = correlationId,
            ClientUrl = clientUrl
        };
    }
}
