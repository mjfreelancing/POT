using Pot.Data.Entities;
using Pot.Shared.Enumerations;

namespace Pot.Data.Repositories.Otp;

public interface IOtpRepository : IRepositoryBase
{
    Task<List<OneTimePasswordEntity>> GetPendingExpiredAsync(OtpReason? reason, DateTime currentDateUtc, CancellationToken cancellationToken);
    Task<int> CountFailedRequestsForUsernameAsync(OtpReason? reason, string? username, DateTime afterDateUtc, CancellationToken cancellationToken);
    Task<List<OneTimePasswordEntity>> GetActiveRequestsForUsernameAsync(OtpReason? reason, string username, CancellationToken cancellationToken);
    Task<List<OneTimePasswordEntity>> GetRequestsForUsernameAndRefCodeAsync(OtpReason reason, string username, string referenceCode, CancellationToken cancellationToken);
    Task<List<OneTimePasswordEntity>> GetRequestsByLinkTokenHashAsync(string linkTokenHash, CancellationToken cancellationToken);
}
