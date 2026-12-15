using Microsoft.EntityFrameworkCore;
using Pot.Data.Annotations;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Pot.Data.Entities;

[Index(nameof(RefreshTokenHash), IsUnique = true)]
[Index(nameof(UserId), nameof(RevokedUtc), nameof(ExpiresUtc))]
[Index(nameof(RevokedUtc), nameof(ExpiresUtc))]
public sealed class AuthSessionEntity : EntityBase
{
    public const int MaxUserAgentLength = 512;
    public const int MaxIpAddressLength = 45;

    [ForeignKey(nameof(User))]
    public int UserId { get; set; }

    public UserEntity User { get; set; } = null!;

    [Required]
    [MediumString]
    public required string RefreshTokenHash { get; set; }

    public required DateTime CreatedUtc { get; set; }
    public required DateTime ExpiresUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }

    // The user's token version when the session was created; a refresh is refused once it falls behind.
    public int TokenVersion { get; set; }

    public DateTime? LastSeenUtc { get; set; }

    [MaxLength(MaxUserAgentLength)]
    public string? UserAgent { get; set; }

    [MaxLength(MaxIpAddressLength)]
    public string? IpAddress { get; set; }
}
