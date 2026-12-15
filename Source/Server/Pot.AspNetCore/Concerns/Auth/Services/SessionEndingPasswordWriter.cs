using AllOverIt.Assertion;
using AllOverIt.Logging.Extensions;
using Pot.App.Concerns.Auth;
using Pot.App.Concerns.Time;
using Pot.Data.Entities;
using Pot.Data.Repositories.Users;

namespace Pot.AspNetCore.Concerns.Auth.Services;

internal sealed class SessionEndingPasswordWriter : ISessionEndingPasswordWriter
{
    private readonly IAuthSessionService _authSessionService;
    private readonly IPersistableUserRepository _userRepository;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger<SessionEndingPasswordWriter> _logger;

    public SessionEndingPasswordWriter(IAuthSessionService authSessionService, IPersistableUserRepository userRepository,
        ITimeProvider timeProvider, ILogger<SessionEndingPasswordWriter> logger)
    {
        _authSessionService = authSessionService.WhenNotNull();
        _userRepository = userRepository.WhenNotNull();
        _timeProvider = timeProvider.WhenNotNull();
        _logger = logger.WhenNotNull();
    }

    public async Task<int> EndSessionsAndMoveVersionAsync(UserEntity user, CancellationToken cancellationToken)
    {
        _logger.LogCall(this, new { userId = user.Id, username = user.Username });

        var nowUtc = _timeProvider.GetUtcDateTimeNow();

        var endedSessionCount = await _authSessionService.RevokeAllSessionsForUserAsync(user.Id, nowUtc, cancellationToken);

        user.TokenVersion++;

        if (endedSessionCount > 0)
        {
            await _userRepository.SaveAsync(cancellationToken);
        }

        _logger.LogInformation("Password write ended {EndedSessionCount} session(s) for user '{UserIdentity}'.",
            endedSessionCount, GetUserIdentity(user));

        return endedSessionCount;
    }

    private static string GetUserIdentity(UserEntity user)
    {
        return user.Id > 0 ? user.Id.ToString() : user.Username;
    }
}
