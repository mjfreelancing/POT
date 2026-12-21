using Pot.Shared.DependencyInjection;

namespace Pot.App.Features.Users.InvitationExpiry;

/// <summary>
/// Expires invitations that were never used, moving their account to the <c>Expired</c> status and telling the
/// invited person.
/// </summary>
/// <remarks>
/// The move is driven by the background sweep, not by a person's action. The expiry email is queued exactly once,
/// when the account moves from <c>Pending</c> to <c>Expired</c>.
/// </remarks>
public interface IInvitationExpiryService : IPotScopedDependency
{
    /// <summary>
    /// Moves every unused invitation whose lifetime has passed to <c>Expired</c>, queues the expiry email for
    /// each one, and expires its link.
    /// </summary>
    /// <param name="cancellationToken">The token used to cancel the operation.</param>
    /// <returns>The number of accounts moved to the expired status.</returns>
    Task<int> ExpireUnusedInvitationsAsync(CancellationToken cancellationToken);
}
