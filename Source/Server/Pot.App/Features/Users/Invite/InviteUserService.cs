using AllOverIt.Assertion;
using AllOverIt.Logging.Extensions;
using AllOverIt.Patterns.Result;
using Microsoft.Extensions.Logging;
using Pot.App.Concerns.Auth;
using Pot.App.Errors;
using Pot.App.Extensions;
using Pot.App.Features.Auth;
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
    private const int InvitationPasswordLength = PasswordGenerator.DefaultLength;

    private readonly IPersistableUserRepository _userRepository;
    private readonly ISessionEndingPasswordWriter _sessionEndingPasswordWriter;
    private readonly ISiteRepository _siteRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IPreUpdateChecker _preUpdateChecker;
    private readonly IUserPasswordHasher _passwordHasher;
    private readonly ISendEmailChannelWriter _sendEmailChannelWriter;
    private readonly ILogger _logger;

    public InviteUserService(IPersistableUserRepository userRepository, ISessionEndingPasswordWriter sessionEndingPasswordWriter,
        ISiteRepository siteRepository, IRoleRepository roleRepository, IPreUpdateChecker preUpdateChecker,
        IUserPasswordHasher passwordHasher, ISendEmailChannelWriter sendEmailChannelWriter, ILogger<InviteUserService> logger)
    {
        _userRepository = userRepository.WhenNotNull();
        _sessionEndingPasswordWriter = sessionEndingPasswordWriter.WhenNotNull();
        _siteRepository = siteRepository.WhenNotNull();
        _roleRepository = roleRepository.WhenNotNull();
        _preUpdateChecker = preUpdateChecker.WhenNotNull();
        _passwordHasher = passwordHasher.WhenNotNull();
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
            var tempPassword = PasswordGenerator.Create(InvitationPasswordLength);
            var tempPasswordHash = _passwordHasher.GetHash(user, tempPassword);

            user = new UserEntity
            {
                Username = input.Username,
                Email = input.Email,
                DisplayName = input.Username,
                Status = UserStatus.Pending,
                PasswordHash = tempPasswordHash,
                Roles = roles,
                Site = currentSite
            };

            await _sessionEndingPasswordWriter.EndSessionsAndMoveVersionAsync(user, cancellationToken);

            await _userRepository.AddAndSaveAsync(user, cancellationToken);

            await SendInvitationEmail(user, tempPassword, cancellationToken);

            return EnrichedResult.Success(true);
        }
    }

    private ValueTask SendInvitationEmail(UserEntity user, string tempPassword, CancellationToken cancellationToken)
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
            TempPassword = tempPassword!,
        };

        return _sendEmailChannelWriter.SubmitAsync(EmailType.Invitation, emailConfig, cancellationToken);
    }
}
