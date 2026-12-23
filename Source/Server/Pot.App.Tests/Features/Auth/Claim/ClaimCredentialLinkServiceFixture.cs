using Microsoft.Extensions.Logging;
using NSubstitute;
using Pot.App.Concerns.Auth;
using Pot.App.Concerns.Time;
using Pot.App.Features.Auth;
using Pot.App.Features.Auth.Claim;
using Pot.App.Features.Auth.Claim.Models;
using Pot.App.Features.Otp;
using Pot.Data.Entities;
using Pot.Data.Repositories.Otp;
using Pot.Data.Repositories.Roles;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;
using Pot.TestUtils;
using Shouldly;

namespace Pot.App.Tests.Features.Auth.Claim;

public class ClaimCredentialLinkServiceFixture : PotFixtureBase
{
    private const string Username = "signup-user";
    private const string RequesterEmail = "signup-user@example.com";
    private const string Token = "raw-link-token";
    private const string Password = "New-Password-1";
    private const string ClientUrl = "https://client.example";

    private readonly IPersistableOtpRepository _otpRepositoryFake = Substitute.For<IPersistableOtpRepository>();
    private readonly IPersistableUserRepository _userRepositoryFake = Substitute.For<IPersistableUserRepository>();
    private readonly ISessionEndingPasswordWriter _sessionEndingPasswordWriterFake = Substitute.For<ISessionEndingPasswordWriter>();
    private readonly IRoleRepository _roleRepositoryFake = Substitute.For<IRoleRepository>();
    private readonly IOtpService _otpServiceFake = Substitute.For<IOtpService>();
    private readonly IUserPasswordHasher _passwordHasherFake = Substitute.For<IUserPasswordHasher>();
    private readonly ISendEmailChannelWriter _emailWriterFake = Substitute.For<ISendEmailChannelWriter>();
    private readonly ITimeProvider _timeProviderFake = Substitute.For<ITimeProvider>();
    private readonly ILogger<ClaimCredentialLinkService> _loggerFake = Substitute.For<ILogger<ClaimCredentialLinkService>>();

    public class ClaimAsync : ClaimCredentialLinkServiceFixture
    {
        [Fact]
        public async Task Should_Refuse_A_Token_That_Matches_Nothing()
        {
            ArrangeTokenLookup(Array.Empty<OneTimePasswordEntity>());

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Invalid);
        }

        [Fact]
        public async Task Should_Refuse_An_Expired_Link()
        {
            ArrangeTokenLookup([CreateOtp(OtpStatus.Expired)]);

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Expired);
        }

        [Fact]
        public async Task Should_Refuse_A_Used_Link()
        {
            ArrangeTokenLookup([CreateOtp(OtpStatus.Used)]);

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Invalid);
        }

        [Fact]
        public async Task Should_Refuse_An_Active_Invitation_Link_Whose_Lifetime_Has_Passed_Without_Waiting_For_The_Sweep()
        {
            var now = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);

            _timeProviderFake.GetUtcDateTimeNow().Returns(now);

            var otp = CreateOtp(OtpStatus.Active, OtpReason.Invitation);
            otp.ExpiryUtc = now.AddMinutes(-1);

            ArrangeTokenLookup([otp]);

            var user = EntityFactory.CreateUser(EntityFactory.CreateSite(), Username, RequesterEmail, "Signup User");
            user.Status = UserStatus.Pending;
            user.PasswordHash = null;

            _userRepositoryFake
                .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
                .Returns(user);

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Expired);

            await _emailWriterFake
                .DidNotReceive()
                .SubmitAsync(Arg.Any<EmailType>(), Arg.Any<EmailConfigBase>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Create_An_Approval_Account_With_The_Submitted_Password()
        {
            var otp = CreateOtp(OtpStatus.Active);

            ArrangeTokenLookup([otp]);
            ArrangeUsernameFreeThenResolvable();
            ArrangeAdminRole();
            ArrangePasswordHash(Password, "stored-hash");

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Success);

            otp.Status.ShouldBe(OtpStatus.Used);

            _userRepositoryFake
                .Received(1)
                .Add(Arg.Is<UserEntity>(user => user.Username == Username &&
                    user.Status == UserStatus.Approval &&
                    user.PasswordHash == "stored-hash"));

            await _sessionEndingPasswordWriterFake
                .Received(1)
                .EndSessionsAndMoveVersionAsync(
                    Arg.Is<UserEntity>(user => user.Username == Username),
                    Arg.Any<CancellationToken>());

            await _emailWriterFake
                .Received(1)
                .SubmitAsync(EmailType.PasswordSet, Arg.Any<EmailConfigBase>(), Arg.Any<CancellationToken>());

            await _otpRepositoryFake.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Report_A_Username_Taken_At_Claim()
        {
            ArrangeTokenLookup([CreateOtp(OtpStatus.Active)]);

            _userRepositoryFake
                .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
                .Returns(EntityFactory.CreateUser(EntityFactory.CreateSite(), Username));

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.UsernameTaken);

            _userRepositoryFake
                .DidNotReceive()
                .Add(Arg.Any<UserEntity>());
        }

        [Fact]
        public async Task Should_Throttle_Repeated_Failed_Claims()
        {
            ArrangeTokenLookup([CreateOtp(OtpStatus.Used)]);

            _otpServiceFake
                .HasReachedRateLimitAsync(OtpReason.Signup, Username, Arg.Any<CancellationToken>())
                .Returns(true);

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.TooManyAttempts);
        }

        [Fact]
        public async Task Should_Set_The_Password_And_Request_A_Sign_In_When_A_Reset_Link_Is_Claimed()
        {
            var otp = CreateOtp(OtpStatus.Active, OtpReason.PasswordReset);
            var user = EntityFactory.CreateUser(EntityFactory.CreateSite(), Username, RequesterEmail, "Signup User");

            ArrangeTokenLookup([otp]);
            ArrangePasswordHash(Password, "stored-hash");

            _userRepositoryFake
                .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
                .Returns(user);

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Success);
            result.Value.Username.ShouldBe(Username);
            result.Value.SignsIn.ShouldBeTrue();

            user.PasswordHash.ShouldBe("stored-hash");
            otp.Status.ShouldBe(OtpStatus.Used);

            await _sessionEndingPasswordWriterFake
                .Received(1)
                .EndSessionsAndMoveVersionAsync(user, Arg.Any<CancellationToken>());

            await _emailWriterFake
                .Received(1)
                .SubmitAsync(EmailType.PasswordSet, Arg.Any<EmailConfigBase>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Refuse_A_Reset_Link_For_A_User_That_No_Longer_Exists()
        {
            ArrangeTokenLookup([CreateOtp(OtpStatus.Active, OtpReason.PasswordReset)]);

            _userRepositoryFake
                .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
                .Returns((UserEntity?)null);

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Invalid);
        }

        [Fact]
        public async Task Should_Set_The_Password_Enable_And_Request_A_Sign_In_When_An_Invitation_Link_Is_Claimed()
        {
            var otp = CreateOtp(OtpStatus.Active, OtpReason.Invitation);
            var user = EntityFactory.CreateUser(EntityFactory.CreateSite(), Username, RequesterEmail, "Signup User");
            user.Status = UserStatus.Pending;
            user.PasswordHash = null;

            ArrangeTokenLookup([otp]);
            ArrangePasswordHash(Password, "stored-hash");

            _userRepositoryFake
                .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
                .Returns(user);

            var result = await CreateService().ClaimAsync(CreateInput([]), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Success);
            result.Value.Username.ShouldBe(Username);
            result.Value.SignsIn.ShouldBeTrue();

            user.PasswordHash.ShouldBe("stored-hash");
            user.Status.ShouldBe(UserStatus.Enabled);
            otp.Status.ShouldBe(OtpStatus.Used);

            await _sessionEndingPasswordWriterFake
                .Received(1)
                .EndSessionsAndMoveVersionAsync(user, Arg.Any<CancellationToken>());

            await _emailWriterFake
                .Received(1)
                .SubmitAsync(EmailType.PasswordSet, Arg.Any<EmailConfigBase>(), Arg.Any<CancellationToken>());
        }
    }

    private ClaimCredentialLinkService CreateService()
    {
        return new ClaimCredentialLinkService(
            _otpRepositoryFake,
            _userRepositoryFake,
            _sessionEndingPasswordWriterFake,
            _roleRepositoryFake,
            _otpServiceFake,
            _passwordHasherFake,
            _emailWriterFake,
            _timeProviderFake,
            _loggerFake);
    }

    private void ArrangeTokenLookup(params OneTimePasswordEntity[] otps)
    {
        var tokenHash = LinkTokenGenerator.GetHash(Token);

        _otpRepositoryFake
            .GetRequestsByLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns([.. otps]);
    }

    private void ArrangeUsernameFreeThenResolvable()
    {
        // Resolved twice: first to prove the username is free, then to resolve the requester for the
        // confirmation email.
        _userRepositoryFake
            .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
            .Returns((UserEntity?)null, EntityFactory.CreateUser(EntityFactory.CreateSite(), Username, RequesterEmail, "Signup User"));
    }

    private void ArrangeAdminRole()
    {
        _roleRepositoryFake
            .GetByNameAsync(Role.Admin, Arg.Any<CancellationToken>())
            .Returns(new RoleEntity
            {
                RowId = Guid.NewGuid(),
                Name = Role.Admin
            });
    }

    private void ArrangePasswordHash(string password, string hash)
    {
        _passwordHasherFake
            .GetHash(Arg.Any<UserEntity>(), password)
            .Returns(hash);
    }

    private static OneTimePasswordEntity CreateOtp(OtpStatus status, OtpReason? reason = null)
    {
        return new OneTimePasswordEntity
        {
            RowId = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid().ToString("N"),
            Username = Username,
            Email = RequesterEmail,
            Reason = reason ?? OtpReason.Signup,
            Status = status,
            LinkTokenHash = LinkTokenGenerator.GetHash(Token),
            CreatedUtc = DateTime.UtcNow,
            ExpiryUtc = DateTime.UtcNow.AddMinutes(15)
        };
    }

    private static Input CreateInput(Guid[] platformAdminRowIds)
    {
        return new Input
        {
            Token = Token,
            Password = Password,
            PlatformAdminRowIds = platformAdminRowIds,
            ClientUrl = ClientUrl
        };
    }
}
