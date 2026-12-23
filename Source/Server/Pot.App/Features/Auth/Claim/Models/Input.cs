namespace Pot.App.Features.Auth.Claim.Models;

public sealed class Input
{
    public required string Token { get; init; }
    public required string Password { get; init; }
    public required IReadOnlyList<Guid> PlatformAdminRowIds { get; init; }
    public required string ClientUrl { get; init; }
}
