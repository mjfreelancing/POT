namespace Pot.App.Features.Auth.Claim.Models;

public sealed class Output
{
    public required OutputStatus Status { get; init; }
    public required string Message { get; init; }
    public int? RetryMinutes { get; init; }
}
