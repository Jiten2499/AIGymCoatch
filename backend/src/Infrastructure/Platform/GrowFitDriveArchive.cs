using LifeFitAI.Application.Platform;
using LifeFitAI.Application.Storage;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Infrastructure.Platform;

public sealed class GrowFitDriveArchive : IGrowFitDriveArchive
{
    private readonly IPlatformGoogleDriveAccess _access;
    private readonly IGoogleDriveApiClient _drive;

    public GrowFitDriveArchive(IPlatformGoogleDriveAccess access, IGoogleDriveApiClient drive)
    {
        _access = access;
        _drive = drive;
    }

    public async Task<Result<string>> UploadAsync(
        string platform,
        string fileName,
        string contentType,
        Stream content,
        long contentLength,
        CancellationToken cancellationToken)
    {
        var access = await _access.OpenAsync(cancellationToken).ConfigureAwait(false);
        if (access.IsFailure)
        {
            return Result.Failure<string>(access.Error);
        }

        var root = access.Value.Connection.OtherFolderId ?? access.Value.Connection.RootFolderId;
        if (string.IsNullOrWhiteSpace(root))
        {
            return Result.Failure<string>(StorageErrors.NotConnected);
        }

        var folder = await _drive.EnsureNestedFolderAsync(access.Value.AccessToken, root, ["GrowFit", platform], cancellationToken).ConfigureAwait(false);
        if (folder.IsFailure)
        {
            return Result.Failure<string>(folder.Error);
        }

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        var uploaded = await _drive.UploadFromStreamAsync(
            access.Value.AccessToken,
            folder.Value,
            fileName,
            contentType,
            content,
            contentLength,
            cancellationToken).ConfigureAwait(false);
        return uploaded.IsFailure
            ? Result.Failure<string>(uploaded.Error)
            : Result.Success(uploaded.Value.ExternalFileId);
    }

    public async Task<Stream?> OpenReadAsync(string driveFileId, CancellationToken cancellationToken)
    {
        var access = await _access.OpenAsync(cancellationToken).ConfigureAwait(false);
        if (access.IsFailure)
        {
            return null;
        }

        var opened = await _drive.OpenDownloadAsync(access.Value.AccessToken, driveFileId, rangeHeader: null, cancellationToken).ConfigureAwait(false);
        return opened.IsFailure ? null : new DriveDownloadStream(opened.Value);
    }

    private sealed class DriveDownloadStream : Stream
    {
        private readonly GoogleDriveDownloadStream _download;
        private readonly Stream _inner;

        public DriveDownloadStream(GoogleDriveDownloadStream download)
        {
            _download = download;
            _inner = download.Content;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => _inner.CanSeek ? _inner.Length : 0;
        public override long Position { get => _inner.CanSeek ? _inner.Position : 0; set { if (_inner.CanSeek) _inner.Position = value; } }
        public override void Flush() => _inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            _inner.ReadAsync(buffer, offset, count, cancellationToken);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _inner.ReadAsync(buffer, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
                _download.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }

            base.Dispose(disposing);
        }
    }
}
