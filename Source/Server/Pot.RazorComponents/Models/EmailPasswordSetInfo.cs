namespace Pot.RazorComponents.Models;

/// <summary>
/// The content of the confirmation sent after a person sets their password through a credential link.
/// </summary>
public sealed class EmailPasswordSetInfo : EmailConfigBase
{
    /// <summary>Gets the display name of the recipient.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required string DisplayName { get; init; }

    /// <summary>Gets the next step for the recipient, such as awaiting approval or signing in.</summary>
    [EmailFormat(EmailFormatType.Both)]
    public required string NextStep { get; init; }

    /// <inheritdoc />
    [EmailFormat(EmailFormatType.None)]
    public override string RecipientName => DisplayName;
}
