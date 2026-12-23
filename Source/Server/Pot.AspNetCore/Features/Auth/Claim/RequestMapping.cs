using Pot.App.Features.Auth.Claim.Models;

namespace Pot.AspNetCore.Features.Auth.Claim;

internal static class RequestMapping
{
    public static Input MapToInput(this Request request, IReadOnlyList<Guid> platformAdminRowIds, string clientUrl)
    {
        return new Input
        {
            Token = request.Token.Trim(),
            Password = request.Password,
            PlatformAdminRowIds = platformAdminRowIds,
            ClientUrl = clientUrl
        };
    }
}
