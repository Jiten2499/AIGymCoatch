using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Storage;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Storage;

public sealed class PlatformGoogleDriveAccess : IPlatformGoogleDriveAccess
{
    private readonly ITenantStorageConnectionRepository _storage;
    private readonly IGoogleDriveOAuthService _oauth;
    private readonly IStorageSecretProtector _secrets;
    private readonly IUnitOfWork _unitOfWork;

    public PlatformGoogleDriveAccess(
        ITenantStorageConnectionRepository storage,
        IGoogleDriveOAuthService oauth,
        IStorageSecretProtector secrets,
        IUnitOfWork unitOfWork)
    {
        _storage = storage;
        _oauth = oauth;
        _secrets = secrets;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<(PlatformStorageConnection Connection, string AccessToken)>> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = await _storage.GetPlatformAsync(StorageProviderKind.GoogleDrive, cancellationToken).ConfigureAwait(false);
        if (connection is null || string.IsNullOrWhiteSpace(connection.ProtectedRefreshToken))
        {
            return Result.Failure<(PlatformStorageConnection, string)>(StorageErrors.NotConnected);
        }

        if (connection.Status == StorageConnectionStatus.Failed)
        {
            return Result.Failure<(PlatformStorageConnection, string)>(
                string.IsNullOrWhiteSpace(connection.LastError)
                    ? StorageErrors.OAuthRevoked
                    : new Error(StorageErrors.OAuthRevoked.Code, connection.LastError));
        }

        if (connection.Status != StorageConnectionStatus.Connected)
        {
            return Result.Failure<(PlatformStorageConnection, string)>(StorageErrors.NotConnected);
        }

        var refreshToken = _secrets.Unprotect(connection.ProtectedRefreshToken);
        if (refreshToken is null)
        {
            // Keep the row so admins can reconnect; clearing the ciphertext is not required.
            connection.MarkFailed("Stored Google credentials could not be decrypted. Reconnect Google Drive.");
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure<(PlatformStorageConnection, string)>(StorageErrors.OAuthRevoked);
        }

        var tokens = await _oauth.RefreshAsync(refreshToken, cancellationToken).ConfigureAwait(false);
        if (tokens.IsFailure)
        {
            if (tokens.Error.Code == StorageErrors.OAuthRevoked.Code)
            {
                connection.MarkRevoked(tokens.Error.Description);
            }
            else
            {
                connection.MarkFailed(tokens.Error.Description);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure<(PlatformStorageConnection, string)>(tokens.Error);
        }

        return Result.Success((connection, tokens.Value.AccessToken));
    }
}
