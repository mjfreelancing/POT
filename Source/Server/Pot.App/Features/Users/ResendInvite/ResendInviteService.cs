using AllOverIt.Assertion;
using AllOverIt.Logging.Extensions;
using AllOverIt.Patterns.Result;
using Microsoft.Extensions.Logging;
using Pot.App.Errors;
using Pot.App.Extensions;
using Pot.App.Features.Otp;
using Pot.App.Features.Otp.Models;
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
    private const int InvitationExpiryMinutes = 7 * 24 * 60;

    private readonly IPersistableUserRepository _userRepository;
    private readonly IOtpService _otpService;
    private readonly ISendEmailChannelWriter _sendEmailChannelWriter;
    private readonly ILogger _logger;

    public ResendInviteService(IPersistableUserRepository userRepository, IOtpService otpService,
        ISendEmailChannelWriter sendEmailChannelWriter, ILogger<ResendInviteService> logger)
    {
        _userRepository = userRepository.WhenNotNull();
        _otpService = otpService.WhenNotNull();
        _sendEmailChannelWriter = sendEmailChannelWriter.WhenNotNull();
        _logger = logger.WhenNotNull();
    }

    /// <inheritdoc />
    public async Task<EnrichedResult<bool>> ResendInviteAsync(Guid userRowId, string clientUrl, CancellationToken cancellationToken)
    {
        _logger.LogCall(this, new { userRowId });

        using (_userRepository.WithTracking())
        {
            var user = await _userRepository.GetForCurrentSiteAsync(userRowId, cancellationToken);

            if (user is null)
            {
                var userError = ApiDetailErrorFactory.CreateEntityNotFoundError("User not found");

                _logger.LogApiError(userError);

                return EnrichedResult.Fail<bool>(userError);
            }

            // Only an outstanding invitation can be re-sent, or one that lapsed so the administrator can re-invite
            // the person; an active user is held back so the caller is not left depending on a link nobody sent them.
            if (user.Status != UserStatus.Pending && user.Status != UserStatus.Expired)
            {
                var statusError = ApiDetailErrorFactory.CreateBadRequestError(
                    nameof(user.Status),
                    "An invitation can only be re-sent while it is still outstanding or after it has expired.");

                _logger.LogApiError(statusError);

                return EnrichedResult.Fail<bool>(statusError);
            }

            // Re-inviting an expired invitation returns the account to Pending before the fresh link is issued, so
            // the account is awaiting its invitation rather than showing as expired.
            if (user.Status == UserStatus.Expired)
            {
                user.Status = UserStatus.Pending;
            }

            // A fresh link is issued and any earlier link for this invitation is invalidated, so the previous
            // one stops working. The account's password stays unset until the link is claimed.
            var otpData = await _otpService.AddOtpDataForUserAsync(
                OtpReason.Invitation,
                user,
                Guid.NewGuid().ToString("N"),
                InvitationExpiryMinutes,
                cancellationToken);

            await SendInvitationEmail(user, otpData, clientUrl, cancellationToken);

            return EnrichedResult.Success(true);
        }
    }

    private ValueTask SendInvitationEmail(UserEntity user, UserOtpData otpData, string clientUrl, CancellationToken cancellationToken)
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
            CredentialLink = $"{clientUrl}/invitation/claim?token={otpData.LinkToken}",
            LinkToken = otpData.LinkToken
        };

        return _sendEmailChannelWriter.SubmitAsync(EmailType.Invitation, emailConfig, cancellationToken);
    }
}
