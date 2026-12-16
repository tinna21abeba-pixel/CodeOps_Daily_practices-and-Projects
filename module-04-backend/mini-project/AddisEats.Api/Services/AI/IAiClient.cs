namespace AddisEats.Api.Services.AI;

using AddisEats.Api.Common;
using AddisEats.Api.Models;

public interface IAiClient
{
    Task<Result<Classification>> ClassifyComplaintAsync(string sanitizedComplaintText, CancellationToken cancellationToken = default);
}
