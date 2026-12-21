namespace Pot.AspNetCore.Concerns.Auth.Models;

/// <summary>Describes the outcome of a sign-in attempt, whether or not tokens were issued.</summary>
/// <param name="Status">The result of the attempt.</param>
/// <param name="Tokens">The tokens issued when the attempt signs the caller in.</param>
public sealed record LoginOutcome(LoginOutcomeStatus Status, AuthTokens? Tokens);
