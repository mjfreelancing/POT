using AllOverIt.Assertion;
using AllOverIt.Logging.Extensions;
using AllOverIt.Patterns.Result;
using Microsoft.Extensions.Logging;
using Pot.App.Errors;
using Pot.App.Extensions;
using Pot.App.Features.Approvals.UpdateStatus.EntityChecks;
using Pot.App.Features.Approvals.UpdateStatus.Mappings;
using Pot.App.Features.Approvals.UpdateStatus.Models;
using Pot.Data.Entities;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;

namespace Pot.App.Features.Approvals.UpdateStatus;

/// <summary>
/// Default implementation of <see cref="IUpdateApprovalService"/>.
/// </summary>
internal sealed class UpdateApprovalService : IUpdateApprovalService
{
    private readonly IPersistableUserRepository _userRepository;
    private readonly ISendEmailChannelWriter _sendEmailChannelWriter;
    private readonly IPreUpdateChecker _preUpdateChecker;
    private readonly ILogger _logger;

    public UpdateApprovalService(IPersistableUserRepository userRepository, ISendEmailChannelWriter sendEmailChannelWriter,
        IPreUpdateChecker preUpdateChecker, ILogger<UpdateApprovalService> logger)
    {
        _userRepository = userRepository.WhenNotNull();
        _sendEmailChannelWriter = sendEmailChannelWriter.WhenNotNull();
        _preUpdateChecker = preUpdateChecker.WhenNotNull();
        _logger = logger.WhenNotNull();
    }

    /// <inheritdoc />
    public async Task<EnrichedResult<Output>> UpdateUserApprovalAsync(Input input, CancellationToken cancellationToken)
    {
        _logger.LogCall(this);

        using (_userRepository.WithTracking())
        {
            var userId = input.RowId;

            // Cross-tenant by design: a platform administrator approves a signup in any site.
            var userToUpdate = await _userRepository.GetByIdForApprovalAsync(input.RowId, cancellationToken);

            if (userToUpdate is null)
            {
                var userNotFoundError = ApiDetailErrorFactory.CreateEntityNotFoundError("The user does not exist");

                _logger.LogApiError(userNotFoundError);

                return EnrichedResult.Fail<Output>(userNotFoundError);
            }

            var apiError = await _preUpdateChecker.CanSaveAsync(input, userToUpdate, cancellationToken);

            if (apiError is not null)
            {
                _logger.LogApiError(apiError);

                return EnrichedResult.Fail<Output>(apiError);
            }

            userToUpdate.Status = input.Status == ApprovalStatus.Approved
                ? UserStatus.Enabled
                : UserStatus.Disabled;

            _ = await _userRepository.SaveAsync(cancellationToken);

            await SendApprovalStatusEmail(userToUpdate, input.Status, input.ClientUrl, cancellationToken);

            var output = userToUpdate.MapToOutput();

            return EnrichedResult.Success(output);
        }
    }

    private ValueTask SendApprovalStatusEmail(UserEntity user, ApprovalStatus status, string clientUrl, CancellationToken cancellationToken)
    {
        var emailConfig = new EmailApprovalStatusInfo
        {
            Username = user.Username,
            DisplayName = user.DisplayName,
            Email = user.Email,
            LoginUrl = $"{clientUrl}/login"
        };

        return status == ApprovalStatus.Approved
            ? _sendEmailChannelWriter.SubmitAsync(EmailType.ApprovalAccepted, emailConfig, cancellationToken)
            : _sendEmailChannelWriter.SubmitAsync(EmailType.ApprovalRejected, emailConfig, cancellationToken);
    }
}
