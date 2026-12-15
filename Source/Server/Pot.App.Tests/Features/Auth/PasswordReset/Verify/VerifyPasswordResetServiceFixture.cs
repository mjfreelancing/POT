using Microsoft.Extensions.Logging;
using NSubstitute;
using Pot.App.Concerns.Auth;
using Pot.App.Concerns.Time;
using Pot.App.Features.Auth.PasswordReset.Verify;
using Pot.App.Features.Auth.PasswordReset.Verify.Models;
using Pot.App.Features.Otp;
using Pot.Data.Entities;
using Pot.Data.Repositories.Otp;
using Pot.Data.Repositories.Users;
using Pot.Shared.Enumerations;
using Pot.TestUtils;
using Shouldly;

namespace Pot.App.Tests.Features.Auth.PasswordReset.Verify;

public class VerifyPasswordResetServiceFixture : PotFixtureBase
{
    private const string Username = "reset-user";
    private const string RequesterEmail = "reset-user@example.com";
    private const string ReferenceCode = "389965";
    private const string VerificationCode = "204446";

    private readonly IPersistableOtpRepository _otpRepositoryFake = Substitute.For<IPersistableOtpRepository>();
    private readonly IPersistableUserRepository _userRepositoryFake = Substitute.For<IPersistableUserRepository>();
    private readonly ISessionEndingPasswordWriter _sessionEndingPasswordWriterFake = Substitute.For<ISessionEndingPasswordWriter>();
    private readonly IOtpService _otpServiceFake = Substitute.For<IOtpService>();
    private readonly ITimeProvider _timeProviderFake = Substitute.For<ITimeProvider>();
    private readonly ILogger<VerifyPasswordResetService> _loggerFake = Substitute.For<ILogger<VerifyPasswordResetService>>();

    public class VerifyResetAsync : VerifyPasswordResetServiceFixture
    {
        [Fact]
        public async Task Should_Call_The_Session_Ending_Password_Writer_And_Keep_The_Callers_Save()
        {
            var user = ArrangeAMatchingReset();

            var result = await CreateService().VerifyResetAsync(CreateInput(), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Success);

            await _sessionEndingPasswordWriterFake
                .Received(1)
                .EndSessionsAndMoveVersionAsync(user, Arg.Any<CancellationToken>());

            await _otpRepositoryFake
                .Received(1)
                .SaveAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Assign_The_Emailed_Temporary_Password_As_The_Stored_Hash()
        {
            var user = ArrangeAMatchingReset();

            _ = await CreateService().VerifyResetAsync(CreateInput(), CancellationToken.None);

            user.PasswordHash.ShouldBe("temp-password-hash");
        }

        [Fact]
        public async Task Should_Propagate_A_Writer_Failure_Without_Saving()
        {
            ArrangeAMatchingReset();

            _sessionEndingPasswordWriterFake
                .EndSessionsAndMoveVersionAsync(Arg.Any<UserEntity>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<int>(new InvalidOperationException("Save failed")));

            await Should.ThrowAsync<InvalidOperationException>(() =>
                CreateService().VerifyResetAsync(CreateInput(), CancellationToken.None));

            await _otpRepositoryFake
                .DidNotReceive()
                .SaveAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Not_Call_The_Writer_When_The_Username_Is_Unknown()
        {
            _userRepositoryFake
                .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
                .Returns((UserEntity?)null);

            var result = await CreateService().VerifyResetAsync(CreateInput(), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Invalid);

            await _sessionEndingPasswordWriterFake
                .DidNotReceive()
                .EndSessionsAndMoveVersionAsync(Arg.Any<UserEntity>(), Arg.Any<CancellationToken>());

            await _otpRepositoryFake
                .DidNotReceive()
                .SaveAsync(Arg.Any<CancellationToken>());
        }
    }

    private UserEntity ArrangeAMatchingReset()
    {
        var user = EntityFactory.CreateUser(EntityFactory.CreateSite(), Username, RequesterEmail, "Reset User");
        user.Id = 7;

        _userRepositoryFake
            .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
            .Returns(user);

        var otp = new OneTimePasswordEntity
        {
            RowId = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid().ToString(),
            Username = Username,
            Email = RequesterEmail,
            Reason = OtpReason.PasswordReset,
            RefCode = ReferenceCode,
            OtpCode = VerificationCode,
            Status = OtpStatus.Active,
            TempPasswordHash = "temp-password-hash",
            CreatedUtc = DateTime.UtcNow,
            ExpiryUtc = DateTime.UtcNow.AddMinutes(15)
        };

        _otpRepositoryFake
            .GetRequestsForUsernameAndRefCodeAsync(OtpReason.PasswordReset, Username, ReferenceCode, Arg.Any<CancellationToken>())
            .Returns([otp]);

        return user;
    }

    private VerifyPasswordResetService CreateService()
    {
        return new VerifyPasswordResetService(
            _otpRepositoryFake,
            _userRepositoryFake,
            _sessionEndingPasswordWriterFake,
            _otpServiceFake,
            _timeProviderFake,
            _loggerFake);
    }

    private static Input CreateInput()
    {
        return new Input
        {
            Username = Username,
            ReferenceCode = ReferenceCode,
            VerificationCode = VerificationCode
        };
    }
}
