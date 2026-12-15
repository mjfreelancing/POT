using AllOverIt.Assertion;
using AllOverIt.Logging.Extensions;
using AllOverIt.Patterns.Result;
using Microsoft.Extensions.Logging;
using Pot.App.Concerns.Auth;
using Pot.App.Errors;
using Pot.App.Extensions;
using Pot.App.Features.Auth;
using Pot.Data.Entities;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;

namespace Pot.App.Features.Users.ResendInvite;

/// <summary>
/// Default implementation of <see cref="IResendInviteService"/>.
/// </summary>
internal sealed class ResendInviteService : IResendInviteService
{
    private const int InvitationPasswordLength = PasswordGenerator.DefaultLength;

    private readonly IPersistableUserRepository _userRepository;
    private readonly ISessionEndingPasswordWriter _sessionEndingPasswordWriter;
    private readonly IUserPasswordHasher _passwordHasher;
    private readonly ISendEmailChannelWriter _sendEmailChannelWriter;
    private readonly ILogger _logger;

    public ResendInviteService(IPersistableUserRepository userRepository, ISessionEndingPasswordWriter sessionEndingPasswordWriter,
        IUserPasswordHasher passwordHasher, ISendEmailChannelWriter sendEmailChannelWriter, ILogger<ResendInviteService> logger)
    {
        _userRepository = userRepository.WhenNotNull();
        _sessionEndingPasswordWriter = sessionEndingPasswordWriter.WhenNotNull();
        _passwordHasher = passwordHasher.WhenNotNull();
        _sendEmailChannelWriter = sendEmailChannelWriter.WhenNotNull();
        _logger = logger.WhenNotNull();
    }

    /// <inheritdoc />
    public async Task<EnrichedResult<bool>> ResendInviteAsync(Guid userRowId, CancellationToken cancellationToken)
    {
        _logger.LogCall(this, new { userRowId });

        using (_userRepository.WithTracking())
        {
            // check if the username is already taken
            var user = await _userRepository.GetForCurrentSiteAsync(userRowId, cancellationToken);

            if (user is null)
            {
                var userError = ApiDetailErrorFactory.CreateEntityNotFoundError("User not found");

                _logger.LogApiError(userError);

                return EnrichedResult.Fail<bool>(userError);
            }

            // Only an outstanding invitation can be re-sent; an active user is held back so the caller is not
            // left depending on a password nobody sent them.
            if (user.Status != UserStatus.Pending)
            {
                var statusError = ApiDetailErrorFactory.CreateBadRequestError(
                    nameof(user.Status),
                    "An invitation can only be re-sent while it is still outstanding.");

                _logger.LogApiError(statusError);

                return EnrichedResult.Fail<bool>(statusError);
            }

            // Need to reset the password because we don't know the previous one (as it was sent via email)
            var tempPassword = PasswordGenerator.Create(InvitationPasswordLength);
            var tempPasswordHash = _passwordHasher.GetHash(user, tempPassword);

            user.PasswordHash = tempPasswordHash;

            await _sessionEndingPasswordWriter.EndSessionsAndMoveVersionAsync(user, cancellationToken);

            await SendInvitationEmail(user, tempPassword, cancellationToken);

            await _userRepository.SaveAsync(cancellationToken);

            return EnrichedResult.Success(true);
        }
    }

    private ValueTask SendInvitationEmail(UserEntity user, string tempPassword, CancellationToken cancellationToken)
    {
        // The administrator re-sending the invitation is the one named as having sent it.
        var inviter = _userRepository.GetCurrentUser(includeSite: true);

        var emailConfig = new EmailInvitationInfo
        {
            Username = user.Username,
            DisplayName = user.DisplayName,
            Email = user.Email,
            SiteName = inviter.Site.Name,
            InvitedByDisplayName = inviter.DisplayName,
            InvitedByUsername = inviter.Username,
            TempPassword = tempPassword!,
        };

        return _sendEmailChannelWriter.SubmitAsync(EmailType.Invitation, emailConfig, cancellationToken);
    }
}
