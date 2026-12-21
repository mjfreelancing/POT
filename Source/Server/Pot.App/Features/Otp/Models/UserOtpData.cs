namespace Pot.App.Features.Otp.Models;

public sealed class UserOtpData
{
    public required string LinkToken { get; init; }
    public required int OtpExpiryMinutes { get; init; }

    public static readonly UserOtpData None = new()
    {
        LinkToken = string.Empty,
        OtpExpiryMinutes = 0
    };
}
