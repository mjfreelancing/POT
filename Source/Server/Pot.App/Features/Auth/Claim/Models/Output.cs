namespace Pot.App.Features.Auth.Claim.Models;

public sealed class Output
{
    public required OutputStatus Status { get; init; }
    public required string Message { get; init; }
    public int? RetryMinutes { get; init; }

    /// <summary>Gets the username the claim acted on, when a flow signs the person in.</summary>
    public string? Username { get; init; }

    /// <summary>Gets whether a successful claim signs the person in.</summary>
    public bool SignsIn { get; init; }
}
