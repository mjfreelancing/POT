using AllOverIt.Assertion;
using AllOverIt.Logging.Extensions;
using AllOverIt.Patterns.Result;
using EntityFramework.Exceptions.Common;
using Microsoft.Extensions.Logging;
using Pot.App.Concerns.Auth;
using Pot.App.Concerns.Time;
using Pot.App.Features.Auth.Claim.Models;
using Pot.App.Features.Otp;
using Pot.Data.Entities;
using Pot.Data.Repositories.Otp;
using Pot.Data.Repositories.Roles;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;

namespace Pot.App.Features.Auth.Claim;

/// <summary>
/// Default implementation of <see cref="IClaimCredentialLinkService"/>.
/// </summary>
internal sealed class ClaimCredentialLinkService : IClaimCredentialLinkService
{
    private const int TooManyAttemptsWaitMinutes = 5;
    private const int MaxAttempts = 3;

    private static readonly EnrichedResult<Output> InvalidOutput = EnrichedResult.Success(new Output
    {
        Status = OutputStatus.Invalid,
        Message = "This link is no longer valid."
    });

    private static readonly EnrichedResult<Output> ExpiredOutput = EnrichedResult.Success(new Output
    {
        Status = OutputStatus.Expired,
        Message = "This link has expired."
    });

    private static readonly EnrichedResult<Output> TooManyAttemptsOutput = EnrichedResult.Success(new Output
    {
        Status = OutputStatus.TooManyAttempts,
        Message = "Too many attempts. Please request a new link.",
        RetryMinutes = TooManyAttemptsWaitMinutes
    });

    private static readonly EnrichedResult<Output> UsernameTakenOutput = EnrichedResult.Success(new Output
    {
        Status = OutputStatus.UsernameTaken,
        Message = "Username is taken. Choose another name."
    });

    private static readonly EnrichedResult<Output> SuccessOutput = EnrichedResult.Success(new Output
    {
        Status = OutputStatus.Success,
        Message = "Success"
    });

    private readonly IPersistableOtpRepository _otpRepository;
    private readonly IPersistableUserRepository _userRepository;
    private readonly ISessionEndingPasswordWriter _sessionEndingPasswordWriter;
    private readonly IRoleRepository _roleRepository;
    private readonly IOtpService _otpService;
    private readonly IUserPasswordHasher _passwordHasher;
    private readonly ISendEmailChannelWriter _sendEmailChannelWriter;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger _logger;

    public ClaimCredentialLinkService(IPersistableOtpRepository otpRepository, IPersistableUserRepository userRepository,
        ISessionEndingPasswordWriter sessionEndingPasswordWriter, IRoleRepository roleRepository, IOtpService otpService,
        IUserPasswordHasher passwordHasher, ISendEmailChannelWriter sendEmailChannelWriter, ITimeProvider timeProvider,
        ILogger<ClaimCredentialLinkService> logger)
    {
        _otpRepository = otpRepository.WhenNotNull();
        _userRepository = userRepository.WhenNotNull();
        _sessionEndingPasswordWriter = sessionEndingPasswordWriter.WhenNotNull();
        _roleRepository = roleRepository;
        _otpService = otpService.WhenNotNull();
        _passwordHasher = passwordHasher.WhenNotNull();
        _sendEmailChannelWriter = sendEmailChannelWriter.WhenNotNull();
        _timeProvider = timeProvider.WhenNotNull();
        _logger = logger.WhenNotNull();
    }

    /// <inheritdoc />
    public async Task<EnrichedResult<Output>> ClaimAsync(Input input, CancellationToken cancellationToken)
    {
        // The token is a credential and must never be logged or echoed into an error.
        _logger.LogCall(this);

        using var otpTracking = _otpRepository.WithTracking();

        var tokenHash = LinkTokenGenerator.GetHash(input.Token);

        var otpEntities = await _otpRepository.GetRequestsByLinkTokenHashAsync(tokenHash, cancellationToken);

        if (otpEntities.Count == 0)
        {
            return InvalidOutput;
        }

        var mostRecentOtp = otpEntities
            .OrderByDescending(otp => otp.CreatedUtc)
            .First();

        if (mostRecentOtp.Status == OtpStatus.Expired)
        {
            return ExpiredOutput;
        }

        if (mostRecentOtp.Status == OtpStatus.Active)
        {
            // Refuse a link whose lifetime has passed at the moment it is used, without waiting for the sweep.
            // The row is left active so the sweep can still move the account of a lapsed invitation to Expired.
            if (mostRecentOtp.ExpiryUtc <= _timeProvider.GetUtcDateTimeNow())
            {
                return ExpiredOutput;
            }

            return await ProcessMatchAsync(mostRecentOtp, input, cancellationToken);
        }

        // A used, invalidated or failed link is refused. The attempt is still counted, so a link cannot be
        // tried without bound.
        var isRateLimited = await _otpService.HasReachedRateLimitAsync(mostRecentOtp.Reason, mostRecentOtp.Username, cancellationToken);

        if (isRateLimited)
        {
            return TooManyAttemptsOutput;
        }

        mostRecentOtp.AttemptCount++;

        if (mostRecentOtp.AttemptCount >= MaxAttempts)
        {
            mostRecentOtp.Status = OtpStatus.Failed;

            return TooManyAttemptsOutput;
        }

        return InvalidOutput;
    }

    private Task<EnrichedResult<Output>> ProcessMatchAsync(OneTimePasswordEntity mostRecentOtp, Input input,
        CancellationToken cancellationToken)
    {
        if (mostRecentOtp.Reason == OtpReason.Signup)
        {
            return CompleteSignupAsync(mostRecentOtp, input, cancellationToken);
        }

        if (mostRecentOtp.Reason == OtpReason.PasswordReset)
        {
            return CompletePasswordResetAsync(mostRecentOtp, input, cancellationToken);
        }

        if (mostRecentOtp.Reason == OtpReason.Invitation)
        {
            return CompleteInvitationAsync(mostRecentOtp, input, cancellationToken);
        }

        return Task.FromResult(InvalidOutput);
    }

    private async Task<EnrichedResult<Output>> CompleteInvitationAsync(OneTimePasswordEntity mostRecentOtp, Input input,
        CancellationToken cancellationToken)
    {
        // Cross-tenant by design: the invited account is resolved by the username carried by its link.
        var user = await _userRepository.GetByUsernameAsync(mostRecentOtp.Username, cancellationToken);

        if (user is null)
        {
            _logger.LogInformation("No user found for the invitation link's username '{Username}'", mostRecentOtp.Username);
            return InvalidOutput;
        }

        user.PasswordHash = _passwordHasher.GetHash(user, input.Password);
        user.Status = UserStatus.Enabled;

        await _sessionEndingPasswordWriter.EndSessionsAndMoveVersionAsync(user, cancellationToken);

        mostRecentOtp.Status = OtpStatus.Used;
        mostRecentOtp.VerifiedUtc = _timeProvider.GetUtcDateTimeNow();

        await _otpRepository.SaveAsync(cancellationToken);

        await SendPasswordSetConfirmationAsync(
            user.Username,
            user.Email,
            user.DisplayName,
            "You can now sign in with your new password.",
            cancellationToken);

        return EnrichedResult.Success(new Output
        {
            Status = OutputStatus.Success,
            Message = "Success",
            Username = user.Username,
            SignsIn = true
        });
    }

    private async Task<EnrichedResult<Output>> CompletePasswordResetAsync(OneTimePasswordEntity mostRecentOtp, Input input,
        CancellationToken cancellationToken)
    {
        // Cross-tenant by design: a signed-out caller resolves the username carried by the link.
        var user = await _userRepository.GetByUsernameAsync(mostRecentOtp.Username, cancellationToken);

        if (user is null)
        {
            _logger.LogInformation("No user found for the reset link's username '{Username}'", mostRecentOtp.Username);
            return InvalidOutput;
        }

        user.PasswordHash = _passwordHasher.GetHash(user, input.Password);

        await _sessionEndingPasswordWriter.EndSessionsAndMoveVersionAsync(user, cancellationToken);

        mostRecentOtp.Status = OtpStatus.Used;
        mostRecentOtp.VerifiedUtc = _timeProvider.GetUtcDateTimeNow();

        await _otpRepository.SaveAsync(cancellationToken);

        await SendPasswordSetConfirmationAsync(
            user.Username,
            user.Email,
            user.DisplayName,
            "You can now sign in with your new password.",
            cancellationToken);

        return EnrichedResult.Success(new Output
        {
            Status = OutputStatus.Success,
            Message = "Success",
            Username = user.Username,
            SignsIn = true
        });
    }

    private async Task<EnrichedResult<Output>> CompleteSignupAsync(OneTimePasswordEntity mostRecentOtp, Input input,
        CancellationToken cancellationToken)
    {
        // Check the username does not exist.
        // Cross-tenant by design: a signed-out caller checks that a username is free before a site exists.
        var user = await _userRepository.GetByUsernameAsync(mostRecentOtp.Username, cancellationToken);

        if (user is not null)
        {
            _logger.LogInformation("The username '{Username}' has been taken", mostRecentOtp.Username);
            return UsernameTakenOutput;
        }

        var site = new SiteEntity
        {
            Name = GetDefaultSiteNameForUser(mostRecentOtp.Username)
        };

        var role = await _roleRepository.GetByNameAsync(Role.Admin, cancellationToken);

        user = new UserEntity
        {
            Username = mostRecentOtp.Username,
            Email = mostRecentOtp.Email,
            DisplayName = mostRecentOtp.Username,
            Status = UserStatus.Approval,
            PasswordHash = _passwordHasher.GetHash(user, input.Password),
            Site = site,
            Roles = [role]
        };

        _userRepository.Add(user);

        await _sessionEndingPasswordWriter.EndSessionsAndMoveVersionAsync(user, cancellationToken);

        mostRecentOtp.Status = OtpStatus.Used;
        mostRecentOtp.VerifiedUtc = _timeProvider.GetUtcDateTimeNow();

        try
        {
            await _otpRepository.SaveAsync(cancellationToken);

            await SendApprovalsToPlatformAdminsAsync(mostRecentOtp.Username, input.PlatformAdminRowIds, input.ClientUrl, cancellationToken);

            await SendPasswordSetConfirmationAsync(
                mostRecentOtp.Username,
                mostRecentOtp.Email,
                mostRecentOtp.Username,
                "Your account is awaiting a platform administrator's approval. You'll receive an email when it is activated.",
                cancellationToken);
        }
        catch (UniqueConstraintException ex)
        {
            if (string.Compare(ex.ConstraintName, "IX_User_Username", StringComparison.OrdinalIgnoreCase) == 0)
            {
                _logger.LogError(ex, "Failed to create user for username '{Username}' - likely taken since the signup link was issued", mostRecentOtp.Username);
                return UsernameTakenOutput;
            }

            if (string.Compare(ex.ConstraintName, "IX_Site_Name", StringComparison.OrdinalIgnoreCase) == 0)
            {
                _logger.LogError(ex, "Failed to create user for username '{Username}' since the assigned site name '{SiteName}' is not unique",
                    mostRecentOtp.Username, GetDefaultSiteNameForUser(mostRecentOtp.Username));

                throw;
            }

            throw;
        }

        return SuccessOutput;
    }

    private async Task SendPasswordSetConfirmationAsync(string username, string email, string displayName, string nextStep,
        CancellationToken cancellationToken)
    {
        var confirmationInfo = new EmailPasswordSetInfo
        {
            Username = username,
            Email = email,
            DisplayName = displayName,
            NextStep = nextStep
        };

        await _sendEmailChannelWriter.SubmitAsync(EmailType.PasswordSet, confirmationInfo, cancellationToken);
    }

    private static string GetDefaultSiteNameForUser(string username)
    {
        return $"{username}'s Site";
    }

    private async Task SendApprovalsToPlatformAdminsAsync(string username, IReadOnlyList<Guid> platformAdminRowIds, string clientUrl,
        CancellationToken cancellationToken)
    {
        // Cross-tenant by design: signup completes anonymously, so the requester is resolved by username.
        var requester = await _userRepository.GetByUsernameAsync(username, cancellationToken);

        var userEmail = requester.WhenNotNull().Email;

        if (platformAdminRowIds.Count == 0)
        {
            _logger.LogWarning(
                "No platform administrators are configured, so nobody was notified that '{Username}' signed up and needs approval. The signup cannot be approved until one is configured.",
                username);

            return;
        }

        // Cross-tenant by design: the recipients are the configured platform administrators, in any site.
        var platformAdmins = await _userRepository.GetByIdsForPlatformNotificationAsync(platformAdminRowIds, cancellationToken);

        var unresolvedRowIds = platformAdminRowIds
            .Except(platformAdmins.Select(platformAdmin => platformAdmin.RowId))
            .ToArray();

        if (unresolvedRowIds.Length > 0)
        {
            _logger.LogWarning(
                "Notified {ResolvedCount} of {ConfiguredCount} configured platform administrators that '{Username}' signed up and needs approval. These configured ids do not resolve to a user: {UnresolvedRowIds}",
                platformAdmins.Count,
                platformAdminRowIds.Count,
                username,
                string.Join(", ", unresolvedRowIds));
        }

        foreach (var platformAdmin in platformAdmins)
        {
            var approvalInfo = new EmailPendingApprovalInfo
            {
                Username = platformAdmin.Username,
                DisplayName = platformAdmin.DisplayName,
                Email = platformAdmin.Email,
                UserUsername = username,
                UserEmail = userEmail,
                PendingApprovalsUrl = $"{clientUrl}/approvals/pending"
            };

            await _sendEmailChannelWriter.SubmitAsync(EmailType.PendingApproval, approvalInfo, cancellationToken);
        }
    }
}
