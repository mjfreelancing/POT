using Microsoft.Extensions.Logging;
using NSubstitute;
using Pot.App.Concerns.Time;
using Pot.AspNetCore.Concerns.Auth.Services;
using Pot.Data.Entities;
using Pot.Data.Repositories.Users;
using Pot.TestUtils;
using Shouldly;

namespace Pot.AspNetCore.Tests.Concerns.Auth.Services;

public class SessionEndingPasswordWriterFixture : PotFixtureBase
{
    public class Constructor : SessionEndingPasswordWriterFixture
    {
        private readonly IAuthSessionService _authSessionServiceFake;
        private readonly IPersistableUserRepository _userRepositoryFake;
        private readonly ITimeProvider _timeProviderFake;
        private readonly ILogger<SessionEndingPasswordWriter> _loggerFake;

        public Constructor()
        {
            _authSessionServiceFake = Substitute.For<IAuthSessionService>();
            _userRepositoryFake = Substitute.For<IPersistableUserRepository>();
            _timeProviderFake = Substitute.For<ITimeProvider>();
            _loggerFake = Substitute.For<ILogger<SessionEndingPasswordWriter>>();
        }

        [Fact]
        public void Should_Throw_When_AuthSessionService_Is_Null()
        {
            var exception = Should.Throw<ArgumentNullException>(() =>
            {
                _ = new SessionEndingPasswordWriter(null!, _userRepositoryFake, _timeProviderFake, _loggerFake);
            });

            exception.ParamName.ShouldBe("authSessionService");
        }

        [Fact]
        public void Should_Throw_When_UserRepository_Is_Null()
        {
            var exception = Should.Throw<ArgumentNullException>(() =>
            {
                _ = new SessionEndingPasswordWriter(_authSessionServiceFake, null!, _timeProviderFake, _loggerFake);
            });

            exception.ParamName.ShouldBe("userRepository");
        }

        [Fact]
        public void Should_Throw_When_TimeProvider_Is_Null()
        {
            var exception = Should.Throw<ArgumentNullException>(() =>
            {
                _ = new SessionEndingPasswordWriter(_authSessionServiceFake, _userRepositoryFake, null!, _loggerFake);
            });

            exception.ParamName.ShouldBe("timeProvider");
        }

        [Fact]
        public void Should_Throw_When_Logger_Is_Null()
        {
            var exception = Should.Throw<ArgumentNullException>(() =>
            {
                _ = new SessionEndingPasswordWriter(_authSessionServiceFake, _userRepositoryFake, _timeProviderFake, null!);
            });

            exception.ParamName.ShouldBe("logger");
        }
    }

    public class EndSessionsAndMoveVersion : SessionEndingPasswordWriterFixture
    {
        private readonly IAuthSessionService _authSessionServiceFake;
        private readonly IPersistableUserRepository _userRepositoryFake;
        private readonly ITimeProvider _timeProviderFake;
        private readonly ILogger<SessionEndingPasswordWriter> _loggerFake;
        private readonly DateTime _nowUtc;

        public EndSessionsAndMoveVersion()
        {
            _authSessionServiceFake = Substitute.For<IAuthSessionService>();
            _userRepositoryFake = Substitute.For<IPersistableUserRepository>();
            _timeProviderFake = Substitute.For<ITimeProvider>();
            _loggerFake = Substitute.For<ILogger<SessionEndingPasswordWriter>>();
            _nowUtc = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

            _timeProviderFake.GetUtcDateTimeNow().Returns(_nowUtc);
        }

        [Fact]
        public async Task Should_Revoke_Only_The_Given_Users_Sessions()
        {
            _authSessionServiceFake
                .RevokeAllSessionsForUserAsync(Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(2);

            var user = CreateUser(id: 7);

            var endedCount = await CreateWriter().EndSessionsAndMoveVersionAsync(user, CancellationToken.None);

            endedCount.ShouldBe(2);

            await _authSessionServiceFake
                .Received(1)
                .RevokeAllSessionsForUserAsync(user.Id, _nowUtc, CancellationToken.None);
        }

        [Fact]
        public async Task Should_Increment_The_Users_TokenVersion()
        {
            var user = CreateUser(id: 7, tokenVersion: 3);

            _ = await CreateWriter().EndSessionsAndMoveVersionAsync(user, CancellationToken.None);

            user.TokenVersion.ShouldBe(4);
        }

        [Fact]
        public async Task Should_Save_Once_When_Sessions_Were_Ended()
        {
            _authSessionServiceFake
                .RevokeAllSessionsForUserAsync(Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(2);

            _ = await CreateWriter().EndSessionsAndMoveVersionAsync(CreateUser(id: 7), CancellationToken.None);

            await _userRepositoryFake.Received(1).SaveAsync(CancellationToken.None);
        }

        [Fact]
        public async Task Should_Not_Save_When_No_Session_Was_Ended()
        {
            var user = CreateUser(id: 7, tokenVersion: 1);

            var endedCount = await CreateWriter().EndSessionsAndMoveVersionAsync(user, CancellationToken.None);

            endedCount.ShouldBe(0);
            user.TokenVersion.ShouldBe(2);

            await _userRepositoryFake.DidNotReceive().SaveAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Log_The_Count_And_User()
        {
            _authSessionServiceFake
                .RevokeAllSessionsForUserAsync(Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(2);

            _ = await CreateWriter().EndSessionsAndMoveVersionAsync(CreateUser(id: 7), CancellationToken.None);

            var message = GetEndedSessionsMessage(_loggerFake);

            message.ShouldContain("ended 2 session(s)");
            message.ShouldContain("user '7'");
        }

        [Fact]
        public async Task Should_Log_Zero_When_No_Session_Was_Ended()
        {
            _ = await CreateWriter().EndSessionsAndMoveVersionAsync(CreateUser(id: 7), CancellationToken.None);

            GetEndedSessionsMessage(_loggerFake).ShouldContain("ended 0 session(s)");
        }

        [Fact]
        public async Task Should_Log_The_Username_When_The_User_Has_No_Identifier()
        {
            _ = await CreateWriter().EndSessionsAndMoveVersionAsync(CreateUser(id: 0, username: "newuser"), CancellationToken.None);

            GetEndedSessionsMessage(_loggerFake).ShouldContain("user 'newuser'");
        }

        [Fact]
        public async Task Should_Propagate_When_Save_Fails()
        {
            _authSessionServiceFake
                .RevokeAllSessionsForUserAsync(Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(2);

            _userRepositoryFake
                .SaveAsync(Arg.Any<CancellationToken>())
                .Returns(Task.FromException<int>(new InvalidOperationException("Save failed")));

            await Should.ThrowAsync<InvalidOperationException>(() =>
                CreateWriter().EndSessionsAndMoveVersionAsync(CreateUser(id: 7), CancellationToken.None));
        }

        private SessionEndingPasswordWriter CreateWriter()
        {
            return new SessionEndingPasswordWriter(_authSessionServiceFake, _userRepositoryFake, _timeProviderFake, _loggerFake);
        }
    }

    private static UserEntity CreateUser(int id, int tokenVersion = 0, string username = "testuser")
    {
        var user = EntityFactory.CreateUser(EntityFactory.CreateSite(), username);
        user.Id = id;
        user.TokenVersion = tokenVersion;

        return user;
    }

    private static string GetEndedSessionsMessage(ILogger<SessionEndingPasswordWriter> logger)
    {
        foreach (var call in logger.ReceivedCalls())
        {
            var arguments = call.GetArguments();
            var state = arguments.Length > 2 ? arguments[2]?.ToString() : null;

            if (state is not null && state.Contains("Password write ended", StringComparison.Ordinal))
            {
                return state;
            }
        }

        return string.Empty;
    }
}
