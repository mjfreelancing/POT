using AllOverIt.Assertion;
using AllOverIt.Logging.Extensions;
using AllOverIt.Patterns.Result;
using Microsoft.Extensions.Logging;
using Pot.App.Errors;
using Pot.App.Extensions;
using Pot.App.Features.Otp;
using Pot.App.Features.Otp.Models;
using Pot.App.Features.Users.Invite.EntityChecks;
using Pot.App.Features.Users.Invite.Models;
using Pot.Data.Entities;
using Pot.Data.Repositories.Roles;
using Pot.Data.Repositories.Sites;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;

namespace Pot.App.Features.Users.Invite;

/// <summary>
/// Default implementation of <see cref="IInviteUserService"/>.
/// </summary>
internal sealed class InviteUserService : IInviteUserService
{
    private const int InvitationExpiryMinutes = 7 * 24 * 60;

    private readonly IPersistableUserRepository _userRepository;
    private readonly ISiteRepository _siteRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IPreUpdateChecker _preUpdateChecker;
    private readonly IOtpService _otpService;
    private readonly ISendEmailChannelWriter _sendEmailChannelWriter;
    private readonly ILogger _logger;

    public InviteUserService(IPersistableUserRepository userRepository, ISiteRepository siteRepository, IRoleRepository roleRepository,
        IPreUpdateChecker preUpdateChecker, IOtpService otpService, ISendEmailChannelWriter sendEmailChannelWriter,
        ILogger<InviteUserService> logger)
    {
        _userRepository = userRepository.WhenNotNull();
        _siteRepository = siteRepository.WhenNotNull();
        _roleRepository = roleRepository.WhenNotNull();
        _preUpdateChecker = preUpdateChecker.WhenNotNull();
        _otpService = otpService.WhenNotNull();
        _sendEmailChannelWriter = sendEmailChannelWriter.WhenNotNull();
        _logger = logger.WhenNotNull();
    }

    /// <inheritdoc />
    public async Task<EnrichedResult<bool>> InviteUserAsync(Input input, CancellationToken cancellationToken)
    {
        _logger.LogCall(this, new { input.Username, input.RoleIds });

        var apiError = await _preUpdateChecker.CanSaveAsync(input, cancellationToken);

        if (apiError is not null)
        {
            _logger.LogApiError(apiError);

            return EnrichedResult.Fail<bool>(apiError);
        }

        using (_userRepository.WithTracking())
        {
            // check if the username is already taken
            // Cross-tenant by design: usernames are unique across every site, so the free name is checked
            // without a site scope.
            var user = await _userRepository.GetByUsernameAsync(input.Username, cancellationToken);

            if (user is not null)
            {
                var userError = ApiDetailErrorFactory.CreateBadRequestError(
                    nameof(input.Username),
                    "The username is already in use.");

                _logger.LogApiError(userError);

                return EnrichedResult.Fail<bool>(userError);
            }

            var currentSite = _siteRepository.GetCurrentSite();
            var roles = await _roleRepository.GetRolesAsync(input.RoleIds, cancellationToken);

            // The account has no password until the person claims the invitation link.
            user = new UserEntity
            {
                Username = input.Username,
                Email = input.Email,
                DisplayName = input.Username,
                Status = UserStatus.Pending,
                PasswordHash = null,
                Roles = roles,
                Site = currentSite
            };

            await _userRepository.AddAndSaveAsync(user, cancellationToken);

            var otpData = await _otpService.AddOtpDataForUserAsync(
                OtpReason.Invitation,
                user,
                Guid.NewGuid().ToString("N"),
                InvitationExpiryMinutes,
                cancellationToken);

            await SendInvitationEmail(user, otpData, input.ClientUrl, cancellationToken);

            return EnrichedResult.Success(true);
        }
    }

    private ValueTask SendInvitationEmail(UserEntity user, UserOtpData otpData, string clientUrl, CancellationToken cancellationToken)
    {
        var inviter = _userRepository.GetCurrentUser(includeSite: false);

        var emailConfig = new EmailInvitationInfo
        {
            Username = user.Username,
            DisplayName = user.DisplayName,
            Email = user.Email,
            SiteName = user.Site.Name,
            InvitedByDisplayName = inviter.DisplayName,
            InvitedByUsername = inviter.Username,
            CredentialLink = $"{clientUrl}/invitation/claim?token={otpData.LinkToken}",
            LinkToken = otpData.LinkToken
        };

        return _sendEmailChannelWriter.SubmitAsync(EmailType.Invitation, emailConfig, cancellationToken);
    }
}
