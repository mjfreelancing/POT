using AllOverIt.Patterns.Result;
using Pot.App.Features.Auth.Claim.Models;
using Pot.Shared.DependencyInjection;

namespace Pot.App.Features.Auth.Claim;

/// <summary>
/// Claims a single-use credential link, setting the password for the flow that issued it.
/// </summary>
/// <remarks>
/// A link proves the mailbox, so the claim carries only the token and the chosen password. The service
/// resolves the token, applies the flow's outcome (a signup creates an account awaiting approval, a reset or
/// invitation sets the password and signs in), and refuses a used, expired or mismatched token.
/// </remarks>
public interface IClaimCredentialLinkService : IPotScopedDependency
{
    /// <summary>
    /// Claims the link identified by the input's token with the supplied password.
    /// </summary>
    /// <param name="input">The token, the chosen password, and the platform administrators to notify.</param>
    /// <param name="cancellationToken">The token used to cancel the operation.</param>
    /// <returns>
    /// An <c>EnrichedResult&lt;Output&gt;</c> reporting the claim outcome. A refused claim is returned as a
    /// successful result whose output status is invalid, expired, too many attempts or username taken, rather
    /// than as an error result.
    /// </returns>
    Task<EnrichedResult<Output>> ClaimAsync(Input input, CancellationToken cancellationToken);
}
