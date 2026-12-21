using AllOverIt.Assertion;
using AllOverIt.Logging.Extensions;
using Microsoft.Extensions.Logging;
using Pot.App.Concerns.Time;
using Pot.Data.Entities;
using Pot.Data.Repositories.Otp;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;

namespace Pot.App.Features.Users.InvitationExpiry;

/// <summary>
/// Default implementation of <see cref="IInvitationExpiryService"/>.
/// </summary>
internal sealed class InvitationExpiryService : IInvitationExpiryService
{
    private readonly IPersistableOtpRepository _otpRepository;
    private readonly IPersistableUserRepository _userRepository;
    private readonly ISendEmailChannelWriter _sendEmailChannelWriter;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger _logger;

    public InvitationExpiryService(IPersistableOtpRepository otpRepository, IPersistableUserRepository userRepository,
        ISendEmailChannelWriter sendEmailChannelWriter, ITimeProvider timeProvider, ILogger<InvitationExpiryService> logger)
    {
        _otpRepository = otpRepository.WhenNotNull();
        _userRepository = userRepository.WhenNotNull();
        _sendEmailChannelWriter = sendEmailChannelWriter.WhenNotNull();
        _timeProvider = timeProvider.WhenNotNull();
        _logger = logger.WhenNotNull();
    }

    /// <inheritdoc />
    public async Task<int> ExpireUnusedInvitationsAsync(CancellationToken cancellationToken)
    {
        _logger.LogCall(this);

        var currentUtc = _timeProvider.GetUtcDateTimeNow();

        using (_otpRepository.WithTracking())
        {
            var expiredInvitations = await _otpRepository.GetPendingExpiredAsync(OtpReason.Invitation, currentUtc, cancellationToken);

            var expiredUserCount = 0;

            foreach (var otp in expiredInvitations)
            {
                otp.Status = OtpStatus.Expired;

                // Cross-tenant by design: the sweep runs with no caller context, and a username is unique across
                // every site.
                var user = await _userRepository.GetByUsernameWithSiteAsync(otp.Username, cancellationToken);

                if (user is null)
                {
                    _logger.LogWarning("No user found for the expired invitation to '{Username}'", otp.Username);

                    continue;
                }

                // The person may have signed in or been re-invited since the link was issued; only an account
                // still awaiting its invitation lapses.
                if (user.Status != UserStatus.Pending)
                {
                    continue;
                }

                user.Status = UserStatus.Expired;

                await SendInvitationExpiredEmailAsync(user, cancellationToken);

                expiredUserCount++;
            }

            await _otpRepository.SaveAsync(cancellationToken);

            _logger.LogDebug("Expired invitation count: {ExpiredInvitationCount}", expiredUserCount);

            return expiredUserCount;
        }
    }

    private ValueTask SendInvitationExpiredEmailAsync(UserEntity user, CancellationToken cancellationToken)
    {
        var emailConfig = new EmailInvitationExpiredInfo
        {
            Username = user.Username,
            Email = user.Email,
            DisplayName = user.DisplayName,
            SiteName = user.Site.Name
        };

        return _sendEmailChannelWriter.SubmitAsync(EmailType.InvitationExpired, emailConfig, cancellationToken);
    }
}
