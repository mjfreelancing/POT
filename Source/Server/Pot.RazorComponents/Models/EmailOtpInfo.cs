namespace Pot.RazorComponents.Models;

public sealed class EmailOtpInfo : EmailConfigBase
{
    /// <summary>Gets the single-use link that completes signup.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required string CredentialLink { get; init; }

    /// <summary>Gets the raw link token, kept out of the rendered message so it appears only inside the link.</summary>
    [EmailFormat(EmailFormatType.None)]
    public required string LinkToken { get; init; }

    /// <summary>Gets the number of minutes the link remains valid.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required int OtpExpiryMinutes { get; init; }
}
