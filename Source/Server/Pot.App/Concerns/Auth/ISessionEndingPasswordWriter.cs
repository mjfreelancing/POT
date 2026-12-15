using Pot.Data.Entities;
using Pot.Shared.DependencyInjection;

namespace Pot.App.Concerns.Auth;

/// <summary>Ends every session belonging to a user whose stored password has just been written.</summary>
public interface ISessionEndingPasswordWriter : IPotScopedDependency
{
    /// <summary>Revokes every unrevoked session for the user and increments the user's token version.</summary>
    /// <param name="user">The user whose stored password was written.</param>
    /// <param name="cancellationToken">A token that can be used to cancel the operation.</param>
    /// <returns>The number of sessions that were ended.</returns>
    Task<int> EndSessionsAndMoveVersionAsync(UserEntity user, CancellationToken cancellationToken);
}
