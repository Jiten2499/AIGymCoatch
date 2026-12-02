using LifeFitAI.Domain.Storage;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Storage;

public interface IPlatformGoogleDriveAccess
{
    Task<Result<(PlatformStorageConnection Connection, string AccessToken)>> OpenAsync(CancellationToken cancellationToken);
}
