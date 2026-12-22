using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Platform;

public sealed class GrowFitChunkUploadTests
{
    private readonly Guid _userId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
    private readonly Guid _tenantId = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb2");

    [Fact]
    public async Task Complete_UploadsTheAssembledPackageToDriveAndPublishesIt()
    {
        var previous = GrowFitBuild.Create(Guid.NewGuid(), GrowFitPlatforms.Android, "1.0.0", 22, "old.apk", "application/vnd.android.package-archive", 4, "growfit/android/old.apk", null);
        var builds = new MemoryBuilds(previous);
        var uploads = new MemoryUploads();
        var chunks = new MemoryChunks();
        var drive = new MemoryDrive();
        var handler = Handler(builds, uploads, chunks, drive, superAdmin: true);

        var started = await handler.Handle(new StartGrowFitUploadCommand("Android", "1.0.1", 23, "growfit.apk", 4, "Next release"), CancellationToken.None);
        started.IsSuccess.Should().BeTrue();
        var chunk = new MemoryStream([0x50, 0x4B, 0x03, 0x04]);
        var appended = await handler.Handle(new AppendGrowFitChunkCommand(started.Value.UploadId, 0, chunk, chunk.Length), CancellationToken.None);
        appended.IsSuccess.Should().BeTrue();

        var completed = await handler.Handle(new CompleteGrowFitUploadCommand(started.Value.UploadId), CancellationToken.None);

        completed.IsSuccess.Should().BeTrue();
        previous.IsPublished.Should().BeFalse();
        builds.Items.Should().ContainSingle(item => item.IsPublished && item.DriveFileId == "drive-file-1");
        drive.Uploaded.Should().ContainSingle();
        chunks.Deleted.Should().Contain(started.Value.UploadId);
    }

    [Fact]
    public async Task Start_RejectsAMember()
    {
        var handler = Handler(new MemoryBuilds(), new MemoryUploads(), new MemoryChunks(), new MemoryDrive(), superAdmin: false);

        var result = await handler.Handle(new StartGrowFitUploadCommand("Android", "1.0.1", 23, "growfit.apk", 4, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(IdentityErrors.Forbidden.Code);
    }

    [Fact]
    public async Task Complete_RejectsAMissingChunk()
    {
        var uploads = new MemoryUploads();
        var handler = Handler(new MemoryBuilds(), uploads, new MemoryChunks(), new MemoryDrive(), superAdmin: true);
        var started = await handler.Handle(new StartGrowFitUploadCommand("Android", "1.0.1", 23, "growfit.apk", 4, null), CancellationToken.None);

        var completed = await handler.Handle(new CompleteGrowFitUploadCommand(started.Value.UploadId), CancellationToken.None);

        completed.IsSuccess.Should().BeFalse();
        completed.Error.Code.Should().Be("growfit.upload_incomplete");
    }

    [Fact]
    public async Task Start_RejectsAnIpaForAndroid()
    {
        var handler = Handler(new MemoryBuilds(), new MemoryUploads(), new MemoryChunks(), new MemoryDrive(), superAdmin: true);

        var result = await handler.Handle(new StartGrowFitUploadCommand("Android", "1.0.1", 23, "growfit.ipa", 4, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("growfit.file_invalid");
    }

    private GrowFitChunkUploadHandler Handler(
        MemoryBuilds builds,
        MemoryUploads uploads,
        MemoryChunks chunks,
        MemoryDrive drive,
        bool superAdmin)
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
        return new GrowFitChunkUploadHandler(actor, roles, permissions, builds, uploads, chunks, drive, audit, unitOfWork, clock, client);
    }

    private sealed class MemoryBuilds : IGrowFitBuildStore
    {
        public MemoryBuilds(params GrowFitBuild[] builds) => Items.AddRange(builds);

        public List<GrowFitBuild> Items { get; } = [];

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

        public Task<GrowFitReleaseSetting?> GetSettingsAsync(CancellationToken cancellationToken) => Task.FromResult<GrowFitReleaseSetting?>(null);

        public Task AddSettingsAsync(GrowFitReleaseSetting setting, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class MemoryUploads : IGrowFitUploadStore
    {
        private readonly List<GrowFitUploadSession> _items = [];

        public Task<GrowFitUploadSession?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_items.SingleOrDefault(item => item.Id == id));

        public Task AddAsync(GrowFitUploadSession session, CancellationToken cancellationToken)
        {
            _items.Add(session);
            return Task.CompletedTask;
        }
    }

    private sealed class MemoryChunks : IGrowFitChunkFiles
    {
        private readonly Dictionary<(Guid, int), byte[]> _parts = [];

        public List<Guid> Deleted { get; } = [];

        public async Task WriteAsync(Guid uploadId, int index, Stream content, CancellationToken cancellationToken)
        {
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            _parts[(uploadId, index)] = buffer.ToArray();
        }

        public Task<Stream> OpenAssembledAsync(Guid uploadId, int chunkCount, CancellationToken cancellationToken)
        {
            var bytes = new List<byte>();
            for (var index = 0; index < chunkCount; index++)
            {
                if (!_parts.TryGetValue((uploadId, index), out var part))
                {
                    throw new FileNotFoundException("missing");
                }

                bytes.AddRange(part);
            }

            return Task.FromResult<Stream>(new MemoryStream(bytes.ToArray()));
        }

        public void Delete(Guid uploadId) => Deleted.Add(uploadId);
    }

    private sealed class MemoryDrive : IGrowFitDriveArchive
    {
        public List<string> Uploaded { get; } = [];

        public Task<Result<string>> UploadAsync(string platform, string fileName, string contentType, Stream content, long contentLength, CancellationToken cancellationToken)
        {
            Uploaded.Add(fileName);
            return Task.FromResult(Result.Success("drive-file-1"));
        }

        public Task<Stream?> OpenReadAsync(string driveFileId, CancellationToken cancellationToken) =>
            Task.FromResult<Stream?>(new MemoryStream([0x50, 0x4B]));
    }
}
