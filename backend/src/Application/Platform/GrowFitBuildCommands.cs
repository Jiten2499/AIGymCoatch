using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed class GrowFitBuildHandler :
    IRequestHandler<GetPublicGrowFitReleaseQuery, Result<GrowFitReleaseView>>,
    IRequestHandler<DownloadPublicGrowFitBuildQuery, Result<GrowFitBuildFile>>,
    IRequestHandler<ListGrowFitBuildsQuery, Result<GrowFitAdminReleaseView>>,
    IRequestHandler<UploadGrowFitBuildCommand, Result<GrowFitBuildView>>,
    IRequestHandler<SetGrowFitBuildPublishedCommand, Result<GrowFitBuildView>>,
    IRequestHandler<UpdateGrowFitReleaseSettingsCommand, Result<GrowFitAdminReleaseView>>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly IGrowFitBuildStore _store;
    private readonly IGrowFitBuildFileStore _files;
    private readonly IGrowFitDriveArchive _drive;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;

    public GrowFitBuildHandler(
        ICurrentActor actor,
        IRoleRepository roles,
        IPermissionService permissions,
        IGrowFitBuildStore store,
        IGrowFitBuildFileStore files,
        IGrowFitDriveArchive drive,
        IAuditLogRepository audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IClientContext client)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _store = store;
        _files = files;
        _drive = drive;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
    }

    public async Task<Result<GrowFitReleaseView>> Handle(GetPublicGrowFitReleaseQuery request, CancellationToken cancellationToken)
    {
        var android = await _store.GetPublishedAsync(GrowFitPlatforms.Android, cancellationToken).ConfigureAwait(false);
        var ios = await _store.GetPublishedAsync(GrowFitPlatforms.Ios, cancellationToken).ConfigureAwait(false);
        var settings = await _store.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new GrowFitReleaseView(PublicView(android), PublicView(ios), settings?.IosInstallUrl));
    }

    public async Task<Result<GrowFitBuildFile>> Handle(DownloadPublicGrowFitBuildQuery request, CancellationToken cancellationToken)
    {
        if (!GrowFitPlatforms.TryNormalize(request.Platform, out var platform))
        {
            return Result.Failure<GrowFitBuildFile>(Error.NotFound("growfit.build_not_found", "That GrowFit build is not available."));
        }

        var build = await _store.GetPublishedAsync(platform, cancellationToken).ConfigureAwait(false);
        if (build is null)
        {
            return Result.Failure<GrowFitBuildFile>(Error.NotFound("growfit.build_not_found", "That GrowFit build is not available."));
        }

        var content = string.IsNullOrWhiteSpace(build.DriveFileId)
            ? await _files.OpenReadAsync(build.StorageKey, cancellationToken).ConfigureAwait(false)
            : await _drive.OpenReadAsync(build.DriveFileId, cancellationToken).ConfigureAwait(false);
        if (content is null)
        {
            return Result.Failure<GrowFitBuildFile>(Error.NotFound("growfit.build_not_found", "That GrowFit build is not available."));
        }

        return Result.Success(new GrowFitBuildFile(content, build.ContentType, build.FileName));
    }

    public async Task<Result<GrowFitAdminReleaseView>> Handle(ListGrowFitBuildsQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<GrowFitAdminReleaseView>(denied.Error);
        }

        return Result.Success(await AdminViewAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<GrowFitBuildView>> Handle(UploadGrowFitBuildCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<GrowFitBuildView>(denied.Error);
        }

        if (!GrowFitPlatforms.TryNormalize(request.Platform, out var platform))
        {
            return Result.Failure<GrowFitBuildView>(new Error("growfit.platform_invalid", "Choose Android or iOS."));
        }

        var extension = Path.GetExtension(request.FileName);
        if ((platform == GrowFitPlatforms.Android && !extension.Equals(".apk", StringComparison.OrdinalIgnoreCase))
            || (platform == GrowFitPlatforms.Ios && !extension.Equals(".ipa", StringComparison.OrdinalIgnoreCase)))
        {
            return Result.Failure<GrowFitBuildView>(new Error("growfit.file_invalid", platform == GrowFitPlatforms.Android ? "Upload an Android .apk file." : "Upload an iOS .ipa file."));
        }

        if (!await HasZipHeaderAsync(request.Content, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<GrowFitBuildView>(new Error("growfit.file_invalid", "The uploaded file is not a valid app package."));
        }

        var current = await _store.GetPublishedAsync(platform, cancellationToken).ConfigureAwait(false);
        current?.Unpublish();

        var id = Guid.NewGuid();
        var storageKey = $"growfit/{platform.ToLowerInvariant()}/{id:N}{extension.ToLowerInvariant()}";
        await _files.SaveAsync(storageKey, request.Content, cancellationToken).ConfigureAwait(false);

        var build = GrowFitBuild.Create(
            id,
            platform,
            request.VersionName.Trim(),
            request.VersionCode,
            Path.GetFileName(request.FileName),
            platform == GrowFitPlatforms.Android ? "application/vnd.android.package-archive" : "application/octet-stream",
            request.ContentLength,
            storageKey,
            string.IsNullOrWhiteSpace(request.ReleaseNotes) ? null : request.ReleaseNotes.Trim());
        await _store.AddAsync(build, cancellationToken).ConfigureAwait(false);
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), _actor.TenantId, _actor.UserId, "GrowFitBuildUploaded", "GrowFitBuild", id, null, platform, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(View(build));
    }

    public async Task<Result<GrowFitBuildView>> Handle(SetGrowFitBuildPublishedCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<GrowFitBuildView>(denied.Error);
        }

        var build = await _store.GetAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (build is null)
        {
            return Result.Failure<GrowFitBuildView>(Error.NotFound("growfit.build_not_found", "That GrowFit build was not found."));
        }

        if (request.IsPublished)
        {
            var current = await _store.GetPublishedAsync(build.Platform, cancellationToken).ConfigureAwait(false);
            if (current is not null && current.Id != build.Id)
            {
                current.Unpublish();
            }

            build.Publish();
        }
        else
        {
            build.Unpublish();
        }

        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), _actor.TenantId, _actor.UserId, request.IsPublished ? "GrowFitBuildPublished" : "GrowFitBuildUnpublished", "GrowFitBuild", build.Id, null, build.Platform, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(View(build));
    }

    public async Task<Result<GrowFitAdminReleaseView>> Handle(UpdateGrowFitReleaseSettingsCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<GrowFitAdminReleaseView>(denied.Error);
        }

        if (!GrowFitReleaseUrls.IsValid(request.IosInstallUrl))
        {
            return Result.Failure<GrowFitAdminReleaseView>(new Error("growfit.ios_url_invalid", "Enter an https install link, or leave the iOS link empty."));
        }

        var settings = await _store.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
        var url = GrowFitReleaseUrls.Normalize(request.IosInstallUrl);
        if (settings is null)
        {
            settings = GrowFitReleaseSetting.Create(url, _clock.UtcNow);
            await _store.AddSettingsAsync(settings, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            settings.SetIosInstallUrl(url, _clock.UtcNow);
        }

        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), _actor.TenantId, _actor.UserId, "GrowFitReleaseSettingsSaved", "GrowFitRelease", null, null, url, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(await AdminViewAsync(cancellationToken).ConfigureAwait(false));
    }

    private async Task<GrowFitAdminReleaseView> AdminViewAsync(CancellationToken cancellationToken)
    {
        var builds = await _store.ListAsync(cancellationToken).ConfigureAwait(false);
        var settings = await _store.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
        return new GrowFitAdminReleaseView(builds.Select(View).ToArray(), settings?.IosInstallUrl);
    }

    private Task<Result> GateAsync(CancellationToken cancellationToken) =>
        PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken);

    private static GrowFitBuildView View(GrowFitBuild build) =>
        new(build.Id, build.Platform, build.VersionName, build.VersionCode, build.FileName, build.FileSize, build.ReleaseNotes, build.IsPublished, build.CreatedAt);

    private static GrowFitPublicBuildView? PublicView(GrowFitBuild? build) =>
        build is null
            ? null
            : new(build.Platform, build.VersionName, build.VersionCode, build.FileName, build.FileSize, build.ReleaseNotes, build.UpdatedAt, $"/growfit/releases/{build.Platform.ToLowerInvariant()}/file");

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
