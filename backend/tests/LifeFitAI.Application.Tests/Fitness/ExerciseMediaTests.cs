using FluentAssertions;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.ExerciseMedia;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Storage;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Storage;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class ExerciseMediaTests
{
    private readonly Guid _tenantId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
    private readonly Guid _userId = Guid.Parse("cccccccc-cccc-4ccc-8ccc-ccccccccccc1");
    private readonly Guid _exerciseId = Guid.Parse("dddddddd-dddd-4ddd-8ddd-ddddddddddd1");
    private readonly DateTime _utc = new(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Limits_RejectUnsupportedVideoTypesAndOversizedFiles()
    {
        ExerciseMediaLimits.IsAllowed(ExerciseMediaType.Video, "video/mp4", "demo.mp4", 1024).Should().BeTrue();
        ExerciseMediaLimits.IsAllowed(ExerciseMediaType.Video, "video/webm", "demo.webm", 1024).Should().BeFalse();
        ExerciseMediaLimits.IsAllowed(ExerciseMediaType.Video, "video/mp4", "demo.mp4", ExerciseMediaLimits.MaxVideoBytes + 1).Should().BeFalse();
        ExerciseMediaLimits.IsAllowed(ExerciseMediaType.Thumbnail, "image/webp", "thumb.webp", 2048).Should().BeTrue();
        ExerciseMediaLimits.IsAllowed(ExerciseMediaType.Thumbnail, "image/gif", "thumb.gif", 2048).Should().BeFalse();
    }

    [Fact]
    public async Task Upload_RejectsInvalidContentType()
    {
        var handler = UploadHandler();
        await using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var result = await handler.Handle(
            new UploadExerciseMediaCommand(_exerciseId, ExerciseMediaType.Video, "demo.webm", "video/webm", stream, 3, 5),
            CancellationToken.None);
        result.Error.Should().Be(FitnessErrors.MediaInvalid);
    }

    [Fact]
    public async Task Upload_RejectsOversizedVideo()
    {
        var handler = UploadHandler();
        await using var stream = new MemoryStream(new byte[] { 1 });
        var result = await handler.Handle(
            new UploadExerciseMediaCommand(_exerciseId, ExerciseMediaType.Video, "demo.mp4", "video/mp4", stream, ExerciseMediaLimits.MaxVideoBytes + 1, 5),
            CancellationToken.None);
        result.Error.Should().Be(FitnessErrors.MediaTooLarge);
    }

    [Fact]
    public async Task Publish_PromotesPrimaryAndArchivesPrevious()
    {
        var exercise = Exercise.CreateCustom(_exerciseId, _tenantId, "Bench Press", null, null, MuscleGroup.Chest, "Barbell", ExerciseType.Strength, WorkoutDifficulty.Intermediate);
        var previous = Domain.Fitness.ExerciseMedia.Create(Guid.NewGuid(), _exerciseId, ExerciseMediaType.Video, "old-file", "folder", "old.mp4", "video/mp4", 10, 4, true, 0);
        previous.Publish();
        var next = Domain.Fitness.ExerciseMedia.Create(Guid.NewGuid(), _exerciseId, ExerciseMediaType.Video, "new-file", "folder", "new.mp4", "video/mp4", 12, 5, false, 0);

        var fitness = Substitute.For<IFitnessRepository>();
        fitness.GetExerciseAsync(_tenantId, _exerciseId, Arg.Any<CancellationToken>()).Returns(exercise);
        var media = Substitute.For<IExerciseMediaRepository>();
        media.GetAsync(next.Id, Arg.Any<CancellationToken>()).Returns(next);
        media.ListPrimaryCandidatesAsync(_exerciseId, ExerciseMediaType.Video, Arg.Any<CancellationToken>()).Returns(new[] { previous });

        var handler = new PublishExerciseMediaCommandHandler(Guard(), Actor(), fitness, media, Unit(), Clock());
        var result = await handler.Handle(new PublishExerciseMediaCommand(next.Id), CancellationToken.None);
        result.IsSuccess.Should().BeTrue();
        next.Status.Should().Be(ExerciseMediaStatus.Published);
        next.IsPrimary.Should().BeTrue();
        previous.Status.Should().Be(ExerciseMediaStatus.Archived);
        previous.IsPrimary.Should().BeFalse();
        previous.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task StreamResolve_RejectsUnpublishedMediaForReaders()
    {
        var exercise = Exercise.CreateCustom(_exerciseId, _tenantId, "Deadlift", null, null, MuscleGroup.Back, "Barbell", ExerciseType.Strength, WorkoutDifficulty.Advanced);
        var pending = Domain.Fitness.ExerciseMedia.Create(Guid.NewGuid(), _exerciseId, ExerciseMediaType.Video, "file", "folder", "demo.mp4", "video/mp4", 10, 5, false, 0);
        var fitness = Substitute.For<IFitnessRepository>();
        fitness.GetExerciseAsync(_tenantId, _exerciseId, Arg.Any<CancellationToken>()).Returns(exercise);
        var media = Substitute.For<IExerciseMediaRepository>();
        media.GetAsync(pending.Id, Arg.Any<CancellationToken>()).Returns(pending);
        var guard = Substitute.For<IOperationGuard>();
        guard.AllowAsync(PermissionCodes.ExerciseRead, FeatureCodes.WorkoutPlans, Arg.Any<CancellationToken>()).Returns(Result.Success());
        guard.AllowAsync(PermissionCodes.ExerciseManage, FeatureCodes.WorkoutPlans, Arg.Any<CancellationToken>())
            .Returns(Result.Failure(IdentityErrors.Forbidden));
        var handler = new ResolveExerciseMediaStreamQueryHandler(guard, Actor(), fitness, media);
        var result = await handler.Handle(new ResolveExerciseMediaStreamQuery(pending.Id, RequirePublished: true), CancellationToken.None);
        result.Error.Should().Be(FitnessErrors.MediaNotPublished);
    }

    [Fact]
    public async Task StreamResolve_AllowsManagersToPreviewUnpublishedMedia()
    {
        var exercise = Exercise.CreateCustom(_exerciseId, _tenantId, "Deadlift", null, null, MuscleGroup.Back, "Barbell", ExerciseType.Strength, WorkoutDifficulty.Advanced);
        var pending = Domain.Fitness.ExerciseMedia.Create(Guid.NewGuid(), _exerciseId, ExerciseMediaType.Video, "file", "folder", "demo.mp4", "video/mp4", 10, 5, false, 0);
        var fitness = Substitute.For<IFitnessRepository>();
        fitness.GetExerciseAsync(_tenantId, _exerciseId, Arg.Any<CancellationToken>()).Returns(exercise);
        var media = Substitute.For<IExerciseMediaRepository>();
        media.GetAsync(pending.Id, Arg.Any<CancellationToken>()).Returns(pending);
        var handler = new ResolveExerciseMediaStreamQueryHandler(Guard(), Actor(), fitness, media);
        var result = await handler.Handle(new ResolveExerciseMediaStreamQuery(pending.Id, RequirePublished: true), CancellationToken.None);
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(pending.Id);
    }

    [Fact]
    public void Summary_BuildsAuthenticatedRelativeUrls()
    {
        var video = Domain.Fitness.ExerciseMedia.Create(Guid.Parse("11111111-1111-4111-8111-111111111111"), _exerciseId, ExerciseMediaType.Video, "v", "f", "demo.mp4", "video/mp4", 10, 5, true, 0);
        video.Publish();
        var thumb = Domain.Fitness.ExerciseMedia.Create(Guid.Parse("22222222-2222-4222-8222-222222222222"), _exerciseId, ExerciseMediaType.Thumbnail, "t", "f", "thumb.webp", "image/webp", 4, null, true, 0);
        thumb.Publish();
        var summary = ExerciseMediaLimits.ToSummary([video, thumb]);
        summary.Should().NotBeNull();
        summary!.VideoAvailable.Should().BeTrue();
        summary.StreamUrl.Should().Be("/api/v1/exercise-media/11111111-1111-4111-8111-111111111111/stream");
        summary.ThumbnailUrl.Should().Be("/api/v1/exercise-media/22222222-2222-4222-8222-222222222222/content");
    }

    private UploadExerciseMediaCommandHandler UploadHandler()
    {
        var fitness = Substitute.For<IFitnessRepository>();
        fitness.GetExerciseAsync(_tenantId, _exerciseId, Arg.Any<CancellationToken>())
            .Returns(Exercise.CreateCustom(_exerciseId, _tenantId, "Curl", null, null, MuscleGroup.Biceps, "Dumbbell", ExerciseType.Strength, WorkoutDifficulty.Beginner));
        return new UploadExerciseMediaCommandHandler(
            Guard(),
            Actor(),
            fitness,
            Substitute.For<IExerciseMediaRepository>(),
            Substitute.For<IPlatformGoogleDriveAccess>(),
            Substitute.For<IGoogleDriveApiClient>(),
            Unit());
    }

    private static IOperationGuard Guard()
    {
        var guard = Substitute.For<IOperationGuard>();
        guard.AllowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        return guard;
    }

    private ICurrentActor Actor()
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.TenantId.Returns(_tenantId);
        actor.UserId.Returns(_userId);
        return actor;
    }

    private IDateTimeProvider Clock()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_utc);
        return clock;
    }

    private static IUnitOfWork Unit()
    {
        var unit = Substitute.For<IUnitOfWork>();
        unit.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        return unit;
    }
}
