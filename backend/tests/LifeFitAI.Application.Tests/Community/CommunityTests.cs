using LifeFitAI.Application.Community;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Application.Storage;
using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.Infrastructure.Persistence.Interceptors;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using FluentAssertions;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Community;

public sealed class CommunityTests
{
    private readonly Guid _gymA = Guid.NewGuid();
    private readonly Guid _gymB = Guid.NewGuid();
    private readonly Guid _author = Guid.NewGuid();
    private readonly Guid _peer = Guid.NewGuid();
    private readonly Guid _outsider = Guid.NewGuid();
    private readonly Guid _moderator = Guid.NewGuid();
    private readonly Guid _session = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Caption_strips_markup_and_rejects_an_overlong_value()
    {
        CommunityText.TryClean("  Done <script>  ", 500, true, out var text).Should().BeTrue();
        text.Should().Be("Done script");
        CommunityText.TryClean(new string('a', 501), 500, false, out _).Should().BeFalse();
        CommunityFollow.Create(Guid.NewGuid(), Guid.NewGuid(), _author, _author).Should().BeNull();
        using var db = CreateDb();
        var version = db.Model.FindEntityType(typeof(CommunityPost))!.FindProperty(nameof(CommunityPost.RowVersion))!;
        version.IsConcurrencyToken.Should().BeTrue();
        version.ValueGenerated.Should().Be(Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate);
    }

    [Fact]
    public void Feed_cursor_compares_time_and_id_in_sql()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=LifeFitAI;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        using var db = new ApplicationDbContext(options);
        var sql = db.CommunityPosts.Where(post => CommunitySql.OlderThan(post.PublishedAt, post.Id, _now, _author)).ToQueryString();
        sql.Should().Contain("<");
        sql.Should().NotContain("OlderThan");
    }

    [Fact]
    public async Task Photo_is_kept_in_private_local_storage_when_drive_is_disabled()
    {
        await using var db = CreateDb();
        await SeedAsync(db);
        var actor = new Actor();
        actor.Use(_author, _gymA);
        var store = new CommunityStore(db);
        var drive = Substitute.For<IFileStorageService>();
        drive.UploadAsync(Arg.Any<FileUploadRequest>(), Arg.Any<CancellationToken>()).Returns(Result.Failure<StoredFileResponse>(StorageErrors.FeatureDisabled));
        var local = new MemoryFiles();
        var posts = new CommunityPostHandler(Guard(actor), actor, store, drive, local, Clock());
        var created = await posts.Handle(new CreateCommunityPostCommand("General", "Photo", null, null, null, false, false, false, false, false, "photo-1"), CancellationToken.None);
        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
        var attached = await posts.Handle(new AttachCommunityMediaCommand(created.Value.Id, "workout.jpg", "image/jpeg", jpeg), CancellationToken.None);
        attached.IsSuccess.Should().BeTrue();
        var queries = new CommunityQueryHandler(Guard(actor), actor, store, drive, local, Substitute.For<IAuditLogRepository>(), Substitute.For<IClientContext>(), Clock());
        var file = await queries.Handle(new GetCommunityMediaQuery(attached.Value.MediaId!.Value), CancellationToken.None);
        file.IsSuccess.Should().BeTrue();
        file.Value.Content.Should().Equal(jpeg);
    }

    [Fact]
    public async Task Members_share_follow_and_moderate_only_inside_the_same_gym()
    {
        await using var db = CreateDb();
        await SeedAsync(db);
        var actor = new Actor();
        var store = new CommunityStore(db);
        var posts = Posts(actor, store);
        var social = Social(actor, store);
        var queries = Queries(actor, store);

        actor.Use(_author, _gymA);
        var created = await posts.Handle(new CreateCommunityPostCommand("Workout", "Stronger <b>today</b>", _session, null, null, true, true, true, true, true, "request-1"), CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        created.Value.Caption.Should().Be("Stronger btoday/b");
        created.Value.Workout!.DurationSeconds.Should().Be(2700);
        created.Value.Workout.ExerciseCount.Should().Be(1);
        created.Value.Workout.SetCount.Should().Be(2);
        created.Value.Workout.Muscles.Should().Be("Chest");
        var repeat = await posts.Handle(new CreateCommunityPostCommand("Workout", "again", _session, null, null, true, true, true, true, true, "request-1"), CancellationToken.None);
        repeat.Value.Id.Should().Be(created.Value.Id);

        actor.Use(_peer, _gymA);
        var stolen = await posts.Handle(new CreateCommunityPostCommand("Workout", "mine", _session, null, null, true, true, true, true, true, null), CancellationToken.None);
        stolen.Error.Code.Should().Be(CommunityErrors.InvalidWorkout.Code);
        (await queries.Handle(new GetCommunityFeedQuery("for-you", null, 20), CancellationToken.None)).Value.Items.Should().ContainSingle(item => item.Id == created.Value.Id);
        actor.Use(_author, _gymA);
        (await posts.Handle(new CreateCommunityPostCommand("General", "Second", null, null, null, false, false, false, false, false, "request-2"), CancellationToken.None)).IsSuccess.Should().BeTrue();
        actor.Use(_peer, _gymA);
        var firstPage = await queries.Handle(new GetCommunityFeedQuery("for-you", null, 1), CancellationToken.None);
        var secondPage = await queries.Handle(new GetCommunityFeedQuery("for-you", firstPage.Value.NextCursor, 1), CancellationToken.None);
        secondPage.Value.Items.Should().ContainSingle();
        secondPage.Value.Items[0].Id.Should().NotBe(firstPage.Value.Items[0].Id);
        actor.Use(_outsider, _gymB);
        (await queries.Handle(new GetCommunityFeedQuery("for-you", null, 20), CancellationToken.None)).Value.Items.Should().BeEmpty();
        actor.Use(_peer, _gymA);
        var liked = await social.Handle(new ToggleCommunityLikeCommand(created.Value.Id), CancellationToken.None);
        liked.Value.LikedByMe.Should().BeTrue();
        liked.Value.LikeCount.Should().Be(1);
        var unliked = await social.Handle(new ToggleCommunityLikeCommand(created.Value.Id), CancellationToken.None);
        unliked.Value.LikeCount.Should().Be(0);
        var reliked = await social.Handle(new ToggleCommunityLikeCommand(created.Value.Id), CancellationToken.None);
        reliked.Value.LikeCount.Should().Be(1);
        var comment = await social.Handle(new AddCommunityCommentCommand(created.Value.Id, "Nice work"), CancellationToken.None);
        comment.IsSuccess.Should().BeTrue();

        actor.Use(_author, _gymA);
        (await db.Notifications.CountAsync(item => item.UserId == _author && item.Type == NotificationType.CommunityLike)).Should().Be(1);
        (await db.Notifications.CountAsync(item => item.UserId == _author && item.Type == NotificationType.CommunityComment)).Should().Be(1);
        (await social.Handle(new FollowCommunityMemberCommand(_author), CancellationToken.None)).Error.Code.Should().Be(CommunityErrors.SelfFollow.Code);

        actor.Use(_peer, _gymA);
        var followed = await social.Handle(new FollowCommunityMemberCommand(_author), CancellationToken.None);
        followed.Value.IsFollowing.Should().BeTrue();
        (await social.Handle(new FollowCommunityMemberCommand(_author), CancellationToken.None)).Value.FollowerCount.Should().Be(1);
        (await db.CommunityFollows.CountAsync(item => item.FollowerUserId == _peer)).Should().Be(1);
        var following = await new CommunityStore(db).FollowingAsync(_gymA, _peer, 20, CancellationToken.None);
        following.Total.Should().Be(1);
        following.Items.Should().ContainSingle(item => item.UserId == _author && item.IsFollowing);
        var report = await social.Handle(new CreateCommunityReportCommand("Post", created.Value.Id, "Spam", "copy"), CancellationToken.None);

        actor.Use(_outsider, _gymA);
        (await social.Handle(new DeleteCommunityCommentCommand(comment.Value.Id), CancellationToken.None)).Error.Code.Should().Be(CommunityErrors.Forbidden.Code);
        (await queries.Handle(new ListCommunityReportsQuery(), CancellationToken.None)).IsFailure.Should().BeTrue();

        actor.Use(_moderator, _gymA);
        (await queries.Handle(new ResolveCommunityReportCommand(report.Value.Id, "HidePost"), CancellationToken.None)).IsSuccess.Should().BeTrue();
        actor.Use(_peer, _gymA);
        (await queries.Handle(new GetCommunityPostQuery(created.Value.Id), CancellationToken.None)).Error.Code.Should().Be(CommunityErrors.NotFound.Code);

        actor.Use(_author, _gymA);
        (await posts.Handle(new DeleteCommunityPostCommand(created.Value.Id), CancellationToken.None)).IsSuccess.Should().BeTrue();
        actor.Use(_peer, _gymA);
        (await queries.Handle(new GetCommunityPostQuery(created.Value.Id), CancellationToken.None)).Error.Code.Should().Be(CommunityErrors.NotFound.Code);
        actor.Use(_outsider, _gymB);
        (await queries.Handle(new GetCommunityFeedQuery("for-you", null, 20), CancellationToken.None)).Value.Items.Should().BeEmpty();
        (await db.WorkoutSessions.CountAsync(item => item.Id == _session)).Should().Be(1);
    }

    private CommunityPostHandler Posts(Actor actor, CommunityStore store) =>
        new(Guard(actor), actor, store, Substitute.For<IFileStorageService>(), Substitute.For<IFileStorage>(), Clock());

    private CommunitySocialHandler Social(Actor actor, CommunityStore store) =>
        new(Guard(actor), actor, store, Clock());

    private CommunityQueryHandler Queries(Actor actor, CommunityStore store) =>
        new(Guard(actor), actor, store, Substitute.For<IFileStorageService>(), Substitute.For<IFileStorage>(), Substitute.For<IAuditLogRepository>(), Substitute.For<IClientContext>(), Clock());

    private IOperationGuard Guard(Actor actor)
    {
        var guard = Substitute.For<IOperationGuard>();
        guard.AllowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
            call.ArgAt<string>(0) == PermissionCodes.CommunityModerate && actor.UserId != _moderator
                ? Result.Failure(CommunityErrors.Forbidden)
                : Result.Success());
        return guard;
    }

    private IDateTimeProvider Clock()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_now);
        return clock;
    }

    private async Task SeedAsync(ApplicationDbContext db)
    {
        db.Tenants.Add(Tenant.Create(_gymA, "North Gym", TenantType.Gym));
        db.Tenants.Add(Tenant.Create(_gymB, "South Gym", TenantType.Gym));
        db.Users.Add(User(_author, "ada@example.com", "Ada", "North"));
        db.Users.Add(User(_peer, "ben@example.com", "Ben", "North"));
        db.Users.Add(User(_outsider, "cam@example.com", "Cam", "South"));
        db.Users.Add(User(_moderator, "mia@example.com", "Mia", "North"));
        db.TenantMembers.Add(TenantMember.Create(Guid.NewGuid(), _gymA, _author, _now));
        db.TenantMembers.Add(TenantMember.Create(Guid.NewGuid(), _gymA, _peer, _now));
        db.TenantMembers.Add(TenantMember.Create(Guid.NewGuid(), _gymA, _moderator, _now));
        db.TenantMembers.Add(TenantMember.Create(Guid.NewGuid(), _gymB, _outsider, _now));
        var exercise = Exercise.CreateSystem(Guid.NewGuid(), "Bench Press", "bench", null, null, MuscleGroup.Chest, null, ExerciseType.Strength, WorkoutDifficulty.Beginner);
        db.Exercises.Add(exercise);
        var session = WorkoutSession.Plan(_session, _author, _gymA, null, null, null);
        session.Start(_now.AddMinutes(-45));
        session.Complete(_now);
        db.WorkoutSessions.Add(session);
        var item = WorkoutSessionExercise.Create(Guid.NewGuid(), _session, exercise.Id, 1, null, _now);
        db.WorkoutSessionExercises.Add(item);
        db.WorkoutSets.Add(WorkoutSet.Record(Guid.NewGuid(), item.Id, 1, 8, 60, null, null, null, true, _now));
        db.WorkoutSets.Add(WorkoutSet.Record(Guid.NewGuid(), item.Id, 2, 6, 70, null, null, null, true, _now));
        await db.SaveChangesAsync();
    }

    private static UserAccount User(Guid id, string email, string first, string last) =>
        UserAccount.Create(id, Guid.NewGuid(), email, null, "hash", "salt", first, last);

    private ApplicationDbContext CreateDb()
    {
        var actor = new Actor();
        actor.Use(_author, _gymA);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(new RowVersionInterceptor(), new AuditableEntityInterceptor(Clock(), actor))
            .Options;
        return new ApplicationDbContext(options);
    }

    private sealed class Actor : ICurrentActor
    {
        public Guid? UserId { get; private set; }

        public Guid? TenantId { get; private set; }

        public void Use(Guid userId, Guid tenantId)
        {
            UserId = userId;
            TenantId = tenantId;
        }
    }

    private sealed class MemoryFiles : IFileStorage
    {
        private readonly Dictionary<string, byte[]> _files = [];

        public bool IsSafeKey(string key) => !string.IsNullOrWhiteSpace(key) && !key.Contains("..", StringComparison.Ordinal);

        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
        {
            _files[key] = content.ToArray();
            return Task.CompletedTask;
        }

        public Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult(_files.TryGetValue(key, out var content) ? content : null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken)
        {
            _files.Remove(key);
            return Task.CompletedTask;
        }
    }

    private sealed class RowVersionInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken)
        {
            foreach (var entry in eventData.Context!.ChangeTracker.Entries())
            {
                var property = entry.Properties.FirstOrDefault(item => item.Metadata.Name == "RowVersion");
                if (property is not null && property.CurrentValue is null)
                {
                    property.CurrentValue = new byte[] { 1 };
                }
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
