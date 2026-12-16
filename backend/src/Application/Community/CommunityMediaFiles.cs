using LifeFitAI.Application.Platform;
using LifeFitAI.Application.Storage;
using LifeFitAI.Domain.Community;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Community;

internal sealed class CommunityMediaFiles
{
    private readonly IFileStorageService _drive;
    private readonly IFileStorage _local;

    public CommunityMediaFiles(IFileStorageService drive, IFileStorage local)
    {
        _drive = drive;
        _local = local;
    }

    public async Task<Result<CommunityPostMedia>> SaveAsync(Guid tenantId, Guid userId, Guid postId, string fileName, string contentType, byte[] content, CancellationToken cancellationToken)
    {
        var mediaId = Guid.NewGuid();
        var uploaded = await _drive.UploadAsync(new FileUploadRequest(tenantId, userId, StorageKeys.OtherKey(tenantId, mediaId), fileName, contentType, content, "CommunityPost", postId), cancellationToken).ConfigureAwait(false);
        if (uploaded.IsSuccess)
        {
            return Result.Success(CommunityPostMedia.Create(mediaId, tenantId, postId, uploaded.Value.Id, contentType, content.Length));
        }

        if (uploaded.Error != StorageErrors.FeatureDisabled)
        {
            return Result.Failure<CommunityPostMedia>(uploaded.Error);
        }

        var key = $"tenants/{tenantId:D}/community/{postId:D}/{mediaId:D}";
        if (!_local.IsSafeKey(key))
        {
            return Result.Failure<CommunityPostMedia>(CommunityErrors.InvalidMedia);
        }

        await _local.SaveAsync(key, content, cancellationToken).ConfigureAwait(false);
        return Result.Success(CommunityPostMedia.CreateLocal(mediaId, tenantId, postId, key, contentType, content.Length));
    }

    public async Task DeleteAsync(Guid tenantId, Guid userId, CommunityPostMedia media, CancellationToken cancellationToken)
    {
        if (media.LocalStorageKey is not null)
        {
            await _local.DeleteAsync(media.LocalStorageKey, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (media.StoredFileId is Guid fileId)
        {
            await _drive.DeleteAsync(tenantId, fileId, userId, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<Result<FileContentResult>> ReadAsync(Guid tenantId, CommunityPostMedia media, CancellationToken cancellationToken)
    {
        if (media.LocalStorageKey is not null)
        {
            var content = await _local.ReadAsync(media.LocalStorageKey, cancellationToken).ConfigureAwait(false);
            return content is null
                ? Result.Failure<FileContentResult>(CommunityErrors.NotFound)
                : Result.Success(new FileContentResult(content, media.ContentType, "photo"));
        }

        return media.StoredFileId is Guid fileId
            ? await _drive.DownloadAsync(new FileDownloadRequest(tenantId, fileId), cancellationToken).ConfigureAwait(false)
            : Result.Failure<FileContentResult>(CommunityErrors.NotFound);
    }
}
