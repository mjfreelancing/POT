using Pot.App.Features.Users.Invite.Models;

namespace Pot.AspNetCore.Features.Users.Invite;

internal static class RequestMapping
{
    public static Input MapToInput(this Request request, string clientUrl)
    {
        return new Input
        {
            Username = request.Username.Trim(),
            Email = request.Email.Trim(),
            RoleIds = request.RoleIds,
            ClientUrl = clientUrl
        };
    }
}
