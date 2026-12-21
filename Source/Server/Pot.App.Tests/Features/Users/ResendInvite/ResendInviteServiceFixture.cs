using Microsoft.Extensions.Logging;
using NSubstitute;
using Pot.App.Features.Otp;
using Pot.App.Features.Otp.Models;
using Pot.App.Features.Users.ResendInvite;
using Pot.Data.Entities;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;
using Pot.TestUtils;
using Shouldly;

namespace Pot.App.Tests.Features.Users.ResendInvite;

public class ResendInviteServiceFixture : PotFixtureBase
{
    private const string ClientUrl = "https://client.example";

    private readonly IPersistableUserRepository _userRepositoryFake = Substitute.For<IPersistableUserRepository>();
    private readonly IOtpService _otpServiceFake = Substitute.For<IOtpService>();
    private readonly ISendEmailChannelWriter _emailWriterFake = Substitute.For<ISendEmailChannelWriter>();

    public class ResendInviteAsync : ResendInviteServiceFixture
    {
        [Fact]
        public async Task Should_Fail_And_Not_Write_When_The_Target_Is_Not_In_The_Callers_Site()
        {
            _userRepositoryFake
                .GetForCurrentSiteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns((UserEntity?)null);

            var result = await CreateService().ResendInviteAsync(Guid.NewGuid(), ClientUrl, CancellationToken.None);

            result.IsSuccess.ShouldBeFalse();

            await _userRepositoryFake.DidNotReceive().SaveAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Fail_And_Not_Write_When_The_User_Is_Neither_Pending_Nor_Expired()
        {
            // Seeded users are enabled, so an invitation cannot be outstanding for them.
            var user = EntityFactory.CreateUser(EntityFactory.CreateSite(), "enabled-user");

            _userRepositoryFake
                .GetForCurrentSiteAsync(user.RowId, Arg.Any<CancellationToken>())
                .Returns(user);

            var result = await CreateService().ResendInviteAsync(user.RowId, ClientUrl, CancellationToken.None);

            result.IsSuccess.ShouldBeFalse();

            await _userRepositoryFake.DidNotReceive().SaveAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Return_An_Expired_User_To_Pending_And_Issue_A_Fresh_Link()
        {
            var user = ArrangeExpiredUser();

            var result = await CreateService().ResendInviteAsync(user.RowId, ClientUrl, CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            user.Status.ShouldBe(UserStatus.Pending);

            await _otpServiceFake
                .Received(1)
                .AddOtpDataForUserAsync(
                    OtpReason.Invitation,
                    user,
                    Arg.Any<string>(),
                    10080,
                    Arg.Any<CancellationToken>());

            await _emailWriterFake.Received(1).SubmitAsync(
                EmailType.Invitation,
                Arg.Is<EmailInvitationInfo>(info => info.Username == "expired-user"),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Issue_A_Fresh_Seven_Day_Link_When_The_User_Is_Pending()
        {
            var user = ArrangePendingUser();

            var result = await CreateService().ResendInviteAsync(user.RowId, ClientUrl, CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();

            await _otpServiceFake
                .Received(1)
                .AddOtpDataForUserAsync(
                    OtpReason.Invitation,
                    user,
                    Arg.Any<string>(),
                    10080,
                    Arg.Any<CancellationToken>());

            await _emailWriterFake.Received(1).SubmitAsync(
                EmailType.Invitation,
                Arg.Is<EmailInvitationInfo>(info => info.Username == "pending-user" &&
                    info.CredentialLink == $"{ClientUrl}/invitation/claim?token=raw-token" &&
                    info.LinkToken == "raw-token"),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Not_Write_The_Users_Password_When_Re_Sending()
        {
            var user = ArrangePendingUser();

            await CreateService().ResendInviteAsync(user.RowId, ClientUrl, CancellationToken.None);

            user.PasswordHash.ShouldBeNull();
        }

        [Fact]
        public async Task Should_Name_The_Site_And_The_Administrator_Re_Sending_The_Invitation()
        {
            var user = ArrangePendingUser();

            await CreateService().ResendInviteAsync(user.RowId, ClientUrl, CancellationToken.None);

            await _emailWriterFake.Received(1).SubmitAsync(
                EmailType.Invitation,
                Arg.Is<EmailInvitationInfo>(info => info.Username == "pending-user" &&
                    info.DisplayName == "Pending User" &&
                    info.RecipientName == "Pending User" &&
                    info.SiteName == "Invite Site" &&
                    info.InvitedByLabel == "Casey Caller (caller)"),
                Arg.Any<CancellationToken>());
        }

        private UserEntity ArrangePendingUser()
        {
            var site = EntityFactory.CreateSite(name: "Invite Site");

            var caller = EntityFactory.CreateUser(site, "caller", "caller@example.com", "Casey Caller");
            var user = EntityFactory.CreateUser(site, "pending-user", "pending@example.com", "Pending User");
            user.Status = UserStatus.Pending;
            user.PasswordHash = null;

            _userRepositoryFake.GetCurrentUser(includeSite: true).Returns(caller);

            _userRepositoryFake
                .GetForCurrentSiteAsync(user.RowId, Arg.Any<CancellationToken>())
                .Returns(user);

            _otpServiceFake
                .AddOtpDataForUserAsync(
                    OtpReason.Invitation,
                    user,
                    Arg.Any<string>(),
                    10080,
                    Arg.Any<CancellationToken>())
                .Returns(new UserOtpData
                {
                    TempPassword = string.Empty,
                    TempPasswordHash = string.Empty,
                    ReferenceCode = string.Empty,
                    OtpCode = string.Empty,
                    LinkToken = "raw-token",
                    OtpExpiryMinutes = 10080
                });

            return user;
        }

        private UserEntity ArrangeExpiredUser()
        {
            var site = EntityFactory.CreateSite(name: "Invite Site");

            var caller = EntityFactory.CreateUser(site, "caller", "caller@example.com", "Casey Caller");
            var user = EntityFactory.CreateUser(site, "expired-user", "expired@example.com", "Expired User");
            user.Status = UserStatus.Expired;
            user.PasswordHash = null;

            _userRepositoryFake.GetCurrentUser(includeSite: true).Returns(caller);

            _userRepositoryFake
                .GetForCurrentSiteAsync(user.RowId, Arg.Any<CancellationToken>())
                .Returns(user);

            _otpServiceFake
                .AddOtpDataForUserAsync(
                    OtpReason.Invitation,
                    user,
                    Arg.Any<string>(),
                    10080,
                    Arg.Any<CancellationToken>())
                .Returns(new UserOtpData
                {
                    TempPassword = string.Empty,
                    TempPasswordHash = string.Empty,
                    ReferenceCode = string.Empty,
                    OtpCode = string.Empty,
                    LinkToken = "raw-token",
                    OtpExpiryMinutes = 10080
                });

            return user;
        }

        private ResendInviteService CreateService()
        {
            return new ResendInviteService(
                _userRepositoryFake,
                _otpServiceFake,
                _emailWriterFake,
                Substitute.For<ILogger<ResendInviteService>>());
        }
    }
}
