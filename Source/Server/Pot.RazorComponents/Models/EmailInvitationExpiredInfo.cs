namespace Pot.RazorComponents.Models;

/// <summary>
/// The content of the message sent when an invitation expires without being used, telling the invited person to
/// ask for another.
/// </summary>
public sealed class EmailInvitationExpiredInfo : EmailConfigBase
{
    /// <summary>Gets the display name of the recipient.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required string DisplayName { get; init; }

    /// <summary>Gets the name of the site the user was invited to.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required string SiteName { get; init; }

    /// <inheritdoc />
    [EmailFormat(EmailFormatType.None)]
    public override string RecipientName => DisplayName;
}
