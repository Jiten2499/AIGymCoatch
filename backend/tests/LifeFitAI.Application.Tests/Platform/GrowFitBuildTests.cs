using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Platform;

public sealed class GrowFitBuildTests
{
    private readonly Guid _userId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
    private readonly Guid _tenantId = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb2");

    [Fact]
    public async Task Upload_PublishesTheNewAndroidBuildAndUnpublishesThePreviousOne()
    {
        var previous = GrowFitBuild.Create(Guid.NewGuid(), GrowFitPlatforms.Android, "1.0.0", 22, "old.apk", "application/vnd.android.package-archive", 4, "growfit/android/old.apk", null);
        var store = new MemoryStore(previous);
        var files = new MemoryFiles();
        var handler = Handler(store, files, superAdmin: true);

        var result = await handler.Handle(Upload("Android", "growfit.apk"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        previous.IsPublished.Should().BeFalse();
        store.Items.Should().ContainSingle(item => item.IsPublished && item.VersionName == "1.0.1");
        files.Saved.Should().ContainSingle();
    }

    [Fact]
    public async Task Upload_RejectsAMember()
    {
        var handler = Handler(new MemoryStore(), new MemoryFiles(), superAdmin: false);

        var result = await handler.Handle(Upload("Android", "growfit.apk"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(IdentityErrors.Forbidden.Code);
    }

    [Fact]
    public async Task Upload_RejectsAnIpaForAndroid()
    {
        var handler = Handler(new MemoryStore(), new MemoryFiles(), superAdmin: true);

        var result = await handler.Handle(Upload("Android", "growfit.ipa"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("growfit.file_invalid");
    }

    [Fact]
    public async Task Download_OpensTheDriveFileWhenTheBuildIsMappedToDrive()
    {
        var published = GrowFitBuild.Create(Guid.NewGuid(), GrowFitPlatforms.Android, "1.0.1", 23, "growfit.apk", "application/vnd.android.package-archive", 4, "growfit/android/live.apk", null);
        published.MapDrive("drive-file-1");
        var store = new MemoryStore(published);
        var files = new MemoryFiles();
        var drive = Substitute.For<IGrowFitDriveArchive>();
        drive.OpenReadAsync("drive-file-1", Arg.Any<CancellationToken>()).Returns(new MemoryStream([0x50, 0x4B]));
        var handler = Handler(store, files, superAdmin: false, drive);

        var result = await handler.Handle(new DownloadPublicGrowFitBuildQuery("Android"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.FileName.Should().Be("growfit.apk");
        files.Opened.Should().BeEmpty();
        await drive.Received(1).OpenReadAsync("drive-file-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublicRelease_ReturnsOnlyPublishedBuilds()
    {
        var published = GrowFitBuild.Create(Guid.NewGuid(), GrowFitPlatforms.Android, "1.0.1", 23, "growfit.apk", "application/vnd.android.package-archive", 4, "growfit/android/live.apk", "Workspace switch fix");
        var hidden = GrowFitBuild.Create(Guid.NewGuid(), GrowFitPlatforms.Ios, "1.0.0", 1, "growfit.ipa", "application/octet-stream", 4, "growfit/ios/old.ipa", null);
        hidden.Unpublish();
        var store = new MemoryStore(published, hidden);
        store.Settings = GrowFitReleaseSetting.Create("https://testflight.apple.com/join/example", DateTime.UtcNow);
        var handler = Handler(store, new MemoryFiles(), superAdmin: false);

        var result = await handler.Handle(new GetPublicGrowFitReleaseQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Android!.VersionName.Should().Be("1.0.1");
        result.Value.Ios.Should().BeNull();
        result.Value.IosInstallUrl.Should().Be("https://testflight.apple.com/join/example");
    }

    private GrowFitBuildHandler Handler(MemoryStore store, MemoryFiles files, bool superAdmin, IGrowFitDriveArchive? drive = null)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(_userId);
        actor.TenantId.Returns(_tenantId);
        var roles = Substitute.For<IRoleRepository>();
        roles.GetRoleNamesAsync(_userId, _tenantId, Arg.Any<CancellationToken>()).Returns(superAdmin ? ["SuperAdmin"] : ["Member"]);
        var permissions = Substitute.For<IPermissionService>();
        permissions.HasPermissionAsync(_userId, _tenantId, PermissionCodes.PlatformAdmin, Arg.Any<CancellationToken>()).Returns(superAdmin);
        var audit = Substitute.For<IAuditLogRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 12, 22, 4, 0, 0, DateTimeKind.Utc));
        var client = Substitute.For<IClientContext>();
        drive ??= Substitute.For<IGrowFitDriveArchive>();
        return new GrowFitBuildHandler(actor, roles, permissions, store, files, drive, audit, unitOfWork, clock, client);
    }

    private static UploadGrowFitBuildCommand Upload(string platform, string fileName)
    {
        var content = new MemoryStream([0x50, 0x4B, 0x03, 0x04]);
        return new UploadGrowFitBuildCommand(platform, "1.0.1", 23, fileName, "application/octet-stream", content, content.Length, "Next release");
    }

    private sealed class MemoryStore : IGrowFitBuildStore
    {
        public MemoryStore(params GrowFitBuild[] builds) => Items.AddRange(builds);

        public List<GrowFitBuild> Items { get; } = [];

        public GrowFitReleaseSetting? Settings { get; set; }

        public Task<IReadOnlyList<GrowFitBuild>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GrowFitBuild>>(Items);

        public Task<GrowFitBuild?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Items.SingleOrDefault(item => item.Id == id));

        public Task<GrowFitBuild?> GetPublishedAsync(string platform, CancellationToken cancellationToken) =>
            Task.FromResult(Items.SingleOrDefault(item => item.Platform == platform && item.IsPublished));

        public Task AddAsync(GrowFitBuild build, CancellationToken cancellationToken)
        {
            Items.Add(build);
            return Task.CompletedTask;
        }

        public Task<GrowFitReleaseSetting?> GetSettingsAsync(CancellationToken cancellationToken) => Task.FromResult(Settings);

        public Task AddSettingsAsync(GrowFitReleaseSetting setting, CancellationToken cancellationToken)
        {
            Settings = setting;
            return Task.CompletedTask;
        }
    }

    private sealed class MemoryFiles : IGrowFitBuildFileStore
    {
        public List<string> Saved { get; } = [];

        public List<string> Opened { get; } = [];

        public Task SaveAsync(string key, Stream content, CancellationToken cancellationToken)
        {
            Saved.Add(key);
            return Task.CompletedTask;
        }

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
        {
            Opened.Add(key);
            return Task.FromResult<Stream?>(new MemoryStream([0x50, 0x4B]));
        }
    }
}
