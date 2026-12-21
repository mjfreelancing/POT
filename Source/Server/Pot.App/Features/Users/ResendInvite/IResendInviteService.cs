using AllOverIt.Patterns.Result;
using Pot.Shared.DependencyInjection;

namespace Pot.App.Features.Users.ResendInvite;

/// <summary>
/// Resends a pending user invitation, or re-invites a user whose invitation expired.
/// </summary>
public interface IResendInviteService : IPotScopedDependency
{
    /// <summary>
    /// Issues a fresh seven-day invitation link and re-queues the invitation email. Any earlier link for the
    /// invitation stops working, and an account that had expired is returned to <c>Pending</c>.
    /// </summary>
    /// <remarks>
    /// The account's password is left unset; it gains one only when the new link is claimed.
    /// </remarks>
    /// <param name="userRowId">The row identifier of the user whose invitation is being resent.</param>
    /// <param name="clientUrl">The public client address used to build the link.</param>
    /// <param name="cancellationToken">The token used to cancel the operation.</param>
    /// <returns>
    /// An <c>EnrichedResult&lt;bool&gt;</c> that is successful once the invitation has been queued, or a failure when
    /// the user does not exist or the invitation is no longer outstanding or expired.
    /// </returns>
    Task<EnrichedResult<bool>> ResendInviteAsync(Guid userRowId, string clientUrl, CancellationToken cancellationToken);
}
