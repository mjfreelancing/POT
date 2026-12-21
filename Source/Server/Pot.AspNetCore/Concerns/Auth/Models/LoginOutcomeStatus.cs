using AllOverIt.Patterns.Enumeration;
using System.Runtime.CompilerServices;

namespace Pot.AspNetCore.Concerns.Auth.Models;

/// <summary>Enumerates the outcomes of a sign-in attempt.</summary>
public sealed class LoginOutcomeStatus : EnrichedEnum<LoginOutcomeStatus>
{
    /// <summary>The caller was authenticated and tokens were issued.</summary>
    public static readonly LoginOutcomeStatus Success = new(1);

    /// <summary>The account awaits a platform administrator's approval.</summary>
    public static readonly LoginOutcomeStatus Approval = new(2);

    /// <summary>The account has no password and a live invitation points at its link.</summary>
    public static readonly LoginOutcomeStatus InvitationLink = new(3);

    /// <summary>The account has no password and its invitation has lapsed.</summary>
    public static readonly LoginOutcomeStatus InvitationExpired = new(4);

    private LoginOutcomeStatus(int value, [CallerMemberName] string? name = default)
        : base(value, name!)
    {
    }
}
