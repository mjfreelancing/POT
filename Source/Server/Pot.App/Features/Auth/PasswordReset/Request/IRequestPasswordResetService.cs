using Pot.App.Features.Auth.PasswordReset.Request.Models;
using Pot.Shared.DependencyInjection;

namespace Pot.App.Features.Auth.PasswordReset.Request;

/// <summary>
/// Requests a password reset for a user and issues the single-use link used to complete it.
/// </summary>
/// <remarks>
/// The request invalidates any active OTPs for the same username and reason, persists a new OTP carrying the link
/// token, and queues a change-password email that holds the link and no password. The request answers identically
/// whether or not the username exists, so callers cannot tell whether an account exists, and it leaves the user's
/// current password untouched until the link is claimed.
/// </remarks>
public interface IRequestPasswordResetService : IPotScopedDependency
{
    /// <summary>
    /// Creates a password reset request for the input's username and sends the associated email.
    /// </summary>
    /// <param name="input">The username to reset, the client address and the correlation identifier to record.</param>
    /// <param name="cancellationToken">The token used to cancel the operation.</param>
    Task RequestResetAsync(Input input, CancellationToken cancellationToken);
}
