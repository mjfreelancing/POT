using Microsoft.Extensions.Logging;
using NSubstitute;
using Pot.App.Concerns.Time;
using Pot.App.Features.Users.InvitationExpiry;
using Pot.Data.Entities;
using Pot.Data.Repositories.Otp;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;
using Pot.TestUtils;
using Shouldly;

namespace Pot.App.Tests.Features.Users.InvitationExpiry;

public class InvitationExpiryServiceFixture : PotFixtureBase
{
    private static readonly DateTime CurrentUtc = new(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);

    private readonly IPersistableOtpRepository _otpRepositoryFake = Substitute.For<IPersistableOtpRepository>();
    private readonly IPersistableUserRepository _userRepositoryFake = Substitute.For<IPersistableUserRepository>();
    private readonly ISendEmailChannelWriter _emailWriterFake = Substitute.For<ISendEmailChannelWriter>();
    private readonly ITimeProvider _timeProviderFake = Substitute.For<ITimeProvider>();

    public class ExpireUnusedInvitationsAsync : InvitationExpiryServiceFixture
    {
        [Fact]
        public async Task Should_Move_A_Pending_User_To_Expired_And_Queue_The_Expiry_Email()
        {
            var site = EntityFactory.CreateSite(name: "Invite Site");
            var user = EntityFactory.CreateUser(site, "invited-user", "invited@example.com", "Invited User");
            user.Status = UserStatus.Pending;
            user.PasswordHash = null;

            var otp = CreateInvitationOtp(user);

            ArrangeExpiredInvitations(otp);
            ArrangeUserLookup(user);

            var result = await CreateService().ExpireUnusedInvitationsAsync(CancellationToken.None);

            result.ShouldBe(1);
            user.Status.ShouldBe(UserStatus.Expired);
            otp.Status.ShouldBe(OtpStatus.Expired);

            await _emailWriterFake.Received(1).SubmitAsync(
                EmailType.InvitationExpired,
                Arg.Is<EmailInvitationExpiredInfo>(info => info.Username == "invited-user" &&
                    info.Email == "invited@example.com" &&
                    info.DisplayName == "Invited User" &&
                    info.SiteName == "Invite Site"),
                Arg.Any<CancellationToken>());

            await _otpRepositoryFake.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Not_Email_Or_Move_A_User_That_Is_No_Longer_Pending()
        {
            var site = EntityFactory.CreateSite(name: "Invite Site");
            var user = EntityFactory.CreateUser(site, "enabled-user", "enabled@example.com", "Enabled User");

            var otp = CreateInvitationOtp(user);

            ArrangeExpiredInvitations(otp);
            ArrangeUserLookup(user);

            var result = await CreateService().ExpireUnusedInvitationsAsync(CancellationToken.None);

            result.ShouldBe(0);
            user.Status.ShouldBe(UserStatus.Enabled);
            otp.Status.ShouldBe(OtpStatus.Expired);

            await _emailWriterFake
                .DidNotReceive()
                .SubmitAsync(Arg.Any<EmailType>(), Arg.Any<EmailConfigBase>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Expire_The_Link_Without_Emailing_When_The_User_Does_Not_Exist()
        {
            var otp = CreateInvitationOtp(user: null);

            ArrangeExpiredInvitations(otp);

            _userRepositoryFake
                .GetByUsernameWithSiteAsync("invited-user", Arg.Any<CancellationToken>())
                .Returns((UserEntity?)null);

            var result = await CreateService().ExpireUnusedInvitationsAsync(CancellationToken.None);

            result.ShouldBe(0);
            otp.Status.ShouldBe(OtpStatus.Expired);

            await _emailWriterFake
                .DidNotReceive()
                .SubmitAsync(Arg.Any<EmailType>(), Arg.Any<EmailConfigBase>(), Arg.Any<CancellationToken>());
        }
    }

    private InvitationExpiryService CreateService()
    {
        return new InvitationExpiryService(
            _otpRepositoryFake,
            _userRepositoryFake,
            _emailWriterFake,
            _timeProviderFake,
            Substitute.For<ILogger<InvitationExpiryService>>());
    }

    private void ArrangeExpiredInvitations(params OneTimePasswordEntity[] otps)
    {
        _timeProviderFake.GetUtcDateTimeNow().Returns(CurrentUtc);

        _otpRepositoryFake
            .GetPendingExpiredAsync(OtpReason.Invitation, CurrentUtc, Arg.Any<CancellationToken>())
            .Returns([.. otps]);
    }

    private void ArrangeUserLookup(UserEntity user)
    {
        _userRepositoryFake
            .GetByUsernameWithSiteAsync(user.Username, Arg.Any<CancellationToken>())
            .Returns(user);
    }

    private static OneTimePasswordEntity CreateInvitationOtp(UserEntity? user)
    {
        return new OneTimePasswordEntity
        {
            RowId = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid().ToString("N"),
            Username = user?.Username ?? "invited-user",
            Email = user?.Email ?? "invited@example.com",
            Reason = OtpReason.Invitation,
            RefCode = "123456",
            OtpCode = "654321",
            Status = OtpStatus.Active,
            LinkTokenHash = "stored-hash",
            CreatedUtc = CurrentUtc.AddDays(-8),
            ExpiryUtc = CurrentUtc.AddDays(-1),
            User = user
        };
    }
}
