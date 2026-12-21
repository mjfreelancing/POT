using Microsoft.Extensions.Logging;
using NSubstitute;
using Pot.App.Features.Auth.Signup.Request;
using Pot.App.Features.Auth.Signup.Request.Models;
using Pot.App.Features.Otp;
using Pot.App.Features.Otp.Models;
using Pot.Data.Entities;
using Pot.Data.Repositories.Users;
using Pot.EmailSender;
using Pot.RazorComponents.Models;
using Pot.Shared.Enumerations;
using Pot.TestUtils;
using Shouldly;

namespace Pot.App.Tests.Features.Auth.Signup.Request;

public class RequestSignupServiceFixture : PotFixtureBase
{
    private const string Username = "signup-user";
    private const string Email = "signup-user@example.com";
    private const string ClientUrl = "https://client.example";

    private readonly IUserRepository _userRepositoryFake = Substitute.For<IUserRepository>();
    private readonly IOtpService _otpServiceFake = Substitute.For<IOtpService>();
    private readonly ISendEmailChannelWriter _emailWriterFake = Substitute.For<ISendEmailChannelWriter>();
    private readonly ILogger<RequestSignupService> _loggerFake = Substitute.For<ILogger<RequestSignupService>>();

    public class RequestSignupAsync : RequestSignupServiceFixture
    {
        [Fact]
        public async Task Should_Send_A_Signup_Email_With_A_Link_And_No_Password()
        {
            _userRepositoryFake
                .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
                .Returns((UserEntity?)null);

            _otpServiceFake
                .AddOtpDataForUserAsync(OtpReason.Signup, Username, Email, Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new UserOtpData
                {
                    TempPassword = string.Empty,
                    TempPasswordHash = string.Empty,
                    ReferenceCode = string.Empty,
                    OtpCode = string.Empty,
                    LinkToken = "raw-token",
                    OtpExpiryMinutes = 15
                });

            var result = await CreateService().RequestSignupAsync(CreateInput(), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.Success);

            await _emailWriterFake.Received(1).SubmitAsync(
                EmailType.Signup,
                Arg.Is<EmailOtpInfo>(info => info.Username == Username &&
                    info.CredentialLink == $"{ClientUrl}/signup/claim?token=raw-token" &&
                    info.LinkToken == "raw-token" &&
                    info.OtpExpiryMinutes == 15),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Not_Send_An_Email_When_The_Username_Is_Taken()
        {
            _userRepositoryFake
                .GetByUsernameAsync(Username, Arg.Any<CancellationToken>())
                .Returns(EntityFactory.CreateUser(EntityFactory.CreateSite(), Username));

            var result = await CreateService().RequestSignupAsync(CreateInput(), CancellationToken.None);

            result.IsSuccess.ShouldBeTrue();
            result.Value!.Status.ShouldBe(OutputStatus.UsernameTaken);

            await _emailWriterFake.DidNotReceive().SubmitAsync(
                Arg.Any<EmailType>(), Arg.Any<EmailConfigBase>(), Arg.Any<CancellationToken>());
        }
    }

    private RequestSignupService CreateService()
    {
        return new RequestSignupService(_userRepositoryFake, _otpServiceFake, _emailWriterFake, _loggerFake);
    }

    private static Input CreateInput()
    {
        return new Input
        {
            Username = Username,
            Email = Email,
            CorrelationId = "correlation-id",
            ClientUrl = ClientUrl
        };
    }
}
