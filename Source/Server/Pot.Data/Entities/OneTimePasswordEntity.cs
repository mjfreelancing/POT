using Microsoft.EntityFrameworkCore;
using Pot.Data.Annotations;
using Pot.Shared.Enumerations;
using System.ComponentModel.DataAnnotations;

namespace Pot.Data.Entities;

// Actual repository query patterns:
// 
// 1. GetPendingExpiredAsync - Find expired OTPs for cleanup:
//    WHERE Status = 'Active' AND ExpiryUtc <= @now [AND Reason = @reason (optional)]
// 
// 2. CountFailedRequestsForUsernameAsync - Rate limiting (account-level):
//    WHERE Username = @username AND Status = 'Failed' AND CreatedUtc >= @afterDate [AND Reason = @reason (optional)]
// 
// 3. GetActiveRequestsForUsernameAsync - Invalidate previous active OTPs:
//    WHERE Username = @username AND Status = 'Active' [AND Reason = @reason (optional)]
//
// 4. GetRequestsByLinkTokenHashAsync - Claim a link:
//    WHERE LinkTokenHash = @linkTokenHash
//
// Note: Reason is optional in methods 1-3, so indexes cannot rely on Reason as leading column


[Index(nameof(Status), nameof(ExpiryUtc))]  // GetPendingExpiredAsync (with or without Reason filter)
[Index(nameof(Username), nameof(Status), nameof(CreatedUtc))]  // CountFailedRequestsForUsernameAsync + GetActiveRequestsForUsernameAsync
[Index(nameof(ExpiryUtc))]  // General expiry cleanup queries
[Index(nameof(LinkTokenHash))]  // GetRequestsByLinkTokenHashAsync
public sealed class OneTimePasswordEntity : EntityBase
{
    // For correlation with telemetry and logs
    [Required]
    [SmallString]
    public required string CorrelationId { get; set; }

    // Username and Email is required for when not an existing user (sign up) and
    // we need the Username because an email can be associated with multiple sites.

    [Required]
    [MediumString]
    [Citext]
    public required string Username { get; set; }

    [Required]
    [MediumString]
    [Citext]
    public required string Email { get; set; }

    public required OtpReason Reason { get; set; }

    public int AttemptCount { get; set; } = 0;

    public required OtpStatus Status { get; set; }

    /// <summary>Gets or sets the hash of the single-use link token, when the request is claimed through a link.</summary>
    [MediumString]
    public string? LinkTokenHash { get; set; }

    public required DateTime CreatedUtc { get; set; }
    public required DateTime ExpiryUtc { get; set; }
    public DateTime? VerifiedUtc { get; set; }

    // Will be null for a new user (signup)
    public UserEntity? User { get; set; }
}
