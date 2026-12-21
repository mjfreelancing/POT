using System.ComponentModel;

namespace Pot.AspNetCore.Features.Auth.Claim;

/// <summary>Carries the single-use link token and the password the person chooses.</summary>
public sealed class Request
{
    /// <summary>The single-use link token</summary>
    [Description("The single-use link token")]
    public required string Token { get; set; }

    /// <summary>The password the person chooses</summary>
    [Description("The password the person chooses")]
    public required string Password { get; set; }
}
