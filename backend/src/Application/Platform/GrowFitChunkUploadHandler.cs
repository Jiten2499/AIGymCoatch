using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed class GrowFitChunkUploadHandler :
    IRequestHandler<StartGrowFitUploadCommand, Result<GrowFitUploadSessionView>>,
    IRequestHandler<AppendGrowFitChunkCommand, Result<GrowFitChunkReceipt>>,
    IRequestHandler<CompleteGrowFitUploadCommand, Result<GrowFitBuildView>>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly IGrowFitBuildStore _builds;
    private readonly IGrowFitUploadStore _uploads;
    private readonly IGrowFitChunkFiles _chunks;
    private readonly IGrowFitDriveArchive _drive;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;

    public GrowFitChunkUploadHandler(
        ICurrentActor actor,
        IRoleRepository roles,
        IPermissionService permissions,
        IGrowFitBuildStore builds,
        IGrowFitUploadStore uploads,
        IGrowFitChunkFiles chunks,
        IGrowFitDriveArchive drive,
        IAuditLogRepository audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IClientContext client)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _builds = builds;
        _uploads = uploads;
        _chunks = chunks;
        _drive = drive;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
    }

    public async Task<Result<GrowFitUploadSessionView>> Handle(StartGrowFitUploadCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<GrowFitUploadSessionView>(denied.Error);
        }

        if (!GrowFitPlatforms.TryNormalize(request.Platform, out var platform))
        {
            return Result.Failure<GrowFitUploadSessionView>(new Error("growfit.platform_invalid", "Choose Android or iOS."));
        }

        var extension = Path.GetExtension(request.FileName);
        if ((platform == GrowFitPlatforms.Android && !extension.Equals(".apk", StringComparison.OrdinalIgnoreCase))
            || (platform == GrowFitPlatforms.Ios && !extension.Equals(".ipa", StringComparison.OrdinalIgnoreCase)))
        {
            return Result.Failure<GrowFitUploadSessionView>(new Error("growfit.file_invalid", platform == GrowFitPlatforms.Android ? "Upload an Android .apk file." : "Upload an iOS .ipa file."));
        }

        var chunkCount = (int)((request.FileSize + GrowFitBuildLimits.ChunkBytes - 1) / GrowFitBuildLimits.ChunkBytes);
        var session = GrowFitUploadSession.Start(
            Guid.NewGuid(),
            platform,
            request.VersionName.Trim(),
            request.VersionCode,
            Path.GetFileName(request.FileName),
            platform == GrowFitPlatforms.Android ? "application/vnd.android.package-archive" : "application/octet-stream",
            request.FileSize,
            string.IsNullOrWhiteSpace(request.ReleaseNotes) ? null : request.ReleaseNotes.Trim(),
            GrowFitBuildLimits.ChunkBytes,
            chunkCount,
            _actor.UserId,
            _clock.UtcNow);
        await _uploads.AddAsync(session, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new GrowFitUploadSessionView(session.Id, session.ChunkSize, session.ChunkCount));
    }

    public async Task<Result<GrowFitChunkReceipt>> Handle(AppendGrowFitChunkCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<GrowFitChunkReceipt>(denied.Error);
        }

        var session = await OwnedOpenSessionAsync(request.UploadId, cancellationToken).ConfigureAwait(false);
        if (session is null)
        {
            return Result.Failure<GrowFitChunkReceipt>(Error.NotFound("growfit.upload_not_found", "That GrowFit upload is not available."));
        }

        var expected = ExpectedChunkSize(session, request.Index);
        if (expected is null || request.ContentLength != expected)
        {
            return Result.Failure<GrowFitChunkReceipt>(new Error("growfit.chunk_invalid", "That upload piece is the wrong size."));
        }

        if (request.Index == 0 && !await HasZipHeaderAsync(request.Content, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<GrowFitChunkReceipt>(new Error("growfit.file_invalid", "The uploaded file is not a valid app package."));
        }

        await _chunks.WriteAsync(session.Id, request.Index, request.Content, cancellationToken).ConfigureAwait(false);
        if (!session.AcceptChunk(request.Index, _clock.UtcNow))
        {
            return Result.Failure<GrowFitChunkReceipt>(new Error("growfit.upload_closed", "That GrowFit upload is no longer open."));
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new GrowFitChunkReceipt(session.HasEveryChunk() ? session.ChunkCount : ReceivedCount(session), session.ChunkCount));
    }

    public async Task<Result<GrowFitBuildView>> Handle(CompleteGrowFitUploadCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<GrowFitBuildView>(denied.Error);
        }

        var session = await OwnedOpenSessionAsync(request.UploadId, cancellationToken).ConfigureAwait(false);
        if (session is null)
        {
            return Result.Failure<GrowFitBuildView>(Error.NotFound("growfit.upload_not_found", "That GrowFit upload is not available."));
        }

        if (!session.HasEveryChunk())
        {
            return Result.Failure<GrowFitBuildView>(new Error("growfit.upload_incomplete", "The app package is missing one or more pieces."));
        }

        Stream assembled;
        try
        {
            assembled = await _chunks.OpenAssembledAsync(session.Id, session.ChunkCount, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return Result.Failure<GrowFitBuildView>(new Error("growfit.upload_incomplete", "The app package is missing one or more pieces."));
        }

        await using (assembled)
        {
            if (assembled.Length != session.FileSize || !await HasZipHeaderAsync(assembled, cancellationToken).ConfigureAwait(false))
            {
                session.Fail(_clock.UtcNow);
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _chunks.Delete(session.Id);
                return Result.Failure<GrowFitBuildView>(new Error("growfit.file_invalid", "The uploaded file is not a valid app package."));
            }

            return await PublishAsync(session, assembled, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<Result<GrowFitBuildView>> PublishAsync(GrowFitUploadSession session, Stream assembled, CancellationToken cancellationToken)
    {

        var driveName = $"{session.VersionName}-{session.VersionCode}-{session.Id:N}{Path.GetExtension(session.FileName).ToLowerInvariant()}";
        var uploaded = await _drive.UploadAsync(session.Platform, driveName, session.ContentType, assembled, session.FileSize, cancellationToken).ConfigureAwait(false);
        if (uploaded.IsFailure)
        {
            return Result.Failure<GrowFitBuildView>(uploaded.Error);
        }

        var current = await _builds.GetPublishedAsync(session.Platform, cancellationToken).ConfigureAwait(false);
        current?.Unpublish();
        var build = GrowFitBuild.Create(
            Guid.NewGuid(),
            session.Platform,
            session.VersionName,
            session.VersionCode,
            session.FileName,
            session.ContentType,
            session.FileSize,
            $"drive/{uploaded.Value}",
            session.ReleaseNotes);
        build.MapDrive(uploaded.Value);
        await _builds.AddAsync(build, cancellationToken).ConfigureAwait(false);
        session.Complete(_clock.UtcNow);
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), _actor.TenantId, _actor.UserId, "GrowFitBuildUploaded", "GrowFitBuild", build.Id, null, session.Platform, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _chunks.Delete(session.Id);
        return Result.Success(new GrowFitBuildView(build.Id, build.Platform, build.VersionName, build.VersionCode, build.FileName, build.FileSize, build.ReleaseNotes, build.IsPublished, build.CreatedAt));
    }

    private async Task<GrowFitUploadSession?> OwnedOpenSessionAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await _uploads.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (session is null || session.CreatedBy != _actor.UserId || session.Status != GrowFitUploadSession.Open || _clock.UtcNow > session.ExpiresAt)
        {
            return null;
        }

        return session;
    }

    private Task<Result> GateAsync(CancellationToken cancellationToken) =>
        PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken);

    private static long? ExpectedChunkSize(GrowFitUploadSession session, int index)
    {
        if (index < 0 || index >= session.ChunkCount)
        {
            return null;
        }

        if (index < session.ChunkCount - 1)
        {
            return session.ChunkSize;
        }

        return session.FileSize - ((long)session.ChunkSize * (session.ChunkCount - 1));
    }

    private static int ReceivedCount(GrowFitUploadSession session) =>
        string.IsNullOrWhiteSpace(session.ReceivedIndexes) ? 0 : session.ReceivedIndexes.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;

    private static async Task<bool> HasZipHeaderAsync(Stream content, CancellationToken cancellationToken)
    {
        if (!content.CanSeek)
        {
            return true;
        }

        var header = new byte[2];
        var read = await content.ReadAsync(header.AsMemory(0, 2), cancellationToken).ConfigureAwait(false);
        content.Position = 0;
        return read == 2 && header[0] == 0x50 && header[1] == 0x4B;
    }
}
