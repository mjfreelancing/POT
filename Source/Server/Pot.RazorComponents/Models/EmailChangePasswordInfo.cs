namespace Pot.RazorComponents.Models;

/// <summary>
/// The content of the message sent when a user asks to reset their password. One email address can belong to
/// accounts in several sites, so the message names the account and its site.
/// </summary>
public sealed class EmailChangePasswordInfo : EmailConfigBase
{
    /// <summary>Gets the display name of the recipient.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required string DisplayName { get; init; }

    /// <summary>Gets the name of the site the account belongs to.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required string SiteName { get; init; }

    /// <summary>Gets the single-use link that completes the reset.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required string CredentialLink { get; init; }

    /// <summary>Gets the raw link token, kept out of the rendered message so it appears only inside the link.</summary>
    [EmailFormat(EmailFormatType.None)]
    public required string LinkToken { get; init; }

    /// <summary>Gets the number of minutes the link remains valid.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required int OtpExpiryMinutes { get; init; }

    /// <summary>Gets the local date and time of the request.</summary>
    [EmailFormat(EmailFormatType.None)]
    public required DateTime RequestedAt { get; init; }

    /// <inheritdoc />
    [EmailFormat(EmailFormatType.None)]
    public override string RecipientName => DisplayName;

    /// <summary>Gets the account as "Display Name (username)".</summary>
    [EmailFormat(EmailFormatType.Both)]
    public string AccountLabel => FormatUserLabel(DisplayName, Username);

    /// <summary>Gets the formatted local date and time of the request.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public string RequestedAtLabel => FormatDateTime(RequestedAt);
}
