using FluentAssertions;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class WorkoutReviewTests
{
    private const string GoodJson = """
        {"summary":"Solid session that matched the plan.","strengths":["Completed every logged set."],"improvements":["Add a pulling movement."],"insights":["Volume rose against the last upper day."],"recommendations":[{"category":"Progression","title":"Bench press","description":"Add a small load once all reps are controlled."},{"category":"Exercise selection","title":"Pull balance","description":"Add a row next session."},{"category":"Nonsense","title":"Skip","description":"Dropped."}]}
        """;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _sessionId = Guid.NewGuid();
    private readonly Guid _dayId = Guid.NewGuid();
    private readonly Guid _exerciseId = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 12, 13, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Parser_KeepsValidSectionsAndDropsUnknownCategories()
    {
        var result = WorkoutReviewParser.Parse("```json\n" + GoodJson + "\n```");

        result.IsSuccess.Should().BeTrue();
        result.Value.Summary.Should().Be("Solid session that matched the plan.");
        result.Value.Strengths.Should().ContainSingle();
        result.Value.Recommendations.Select(item => item.Category).Should().Equal("Progression", "ExerciseSelection");
    }

    [Fact]
    public void Parser_AcceptsPartialOutputAndRejectsEmptyOrInvalidOutput()
    {
        WorkoutReviewParser.Parse("""{"strengths":["Finished the session."]}""").Value.Improvements.Should().BeEmpty();
        WorkoutReviewParser.Parse("{}").Error.Code.Should().Be("ai.invalid_output");
        WorkoutReviewParser.Parse("not json").Error.Code.Should().Be("ai.invalid_output");
        WorkoutReviewParser.Parse("[]").Error.Code.Should().Be("ai.invalid_output");
        WorkoutReviewParser.Parse(null).Error.Code.Should().Be("ai.invalid_output");
    }

    [Fact]
    public void Parser_DropsUnsafeTextAndCapsLists()
    {
        var items = string.Join(',', Enumerable.Range(1, 9).Select(index => $"\"Item number {index}\""));
        var result = WorkoutReviewParser.Parse($$"""{"summary":"We can diagnose this injury.","strengths":["Take medication first.",{{items}}]}""");

        result.Value.Summary.Should().BeEmpty();
        result.Value.Strengths.Should().HaveCount(5).And.NotContain(item => item.Contains("medication"));
    }

    [Fact]
    public void Facts_UseOnlyRecordedSetsAndDeriveIntensityFromRpe()
    {
        var session = Session(SessionStatus.Completed, Exercise(Set(1, 8, 40, 7m, true), Set(2, 8, 40, 8m, true), Set(3, 8, 40, null, false)));

        var facts = WorkoutReviewFactsBuilder.Build(session, null, "Upper", Info());

        facts.SetsCompleted.Should().Be(2);
        facts.SetsLogged.Should().Be(3);
        facts.ExercisesCompleted.Should().Be(1);
        facts.AverageRpe.Should().Be(7.5m);
        facts.Intensity.Should().Be("Moderate");
        facts.DurationMinutes.Should().Be(45);
        facts.MuscleGroups.Should().Equal("Chest");
        facts.PreviousComparison.Should().BeNull();
        WorkoutReviewFactsBuilder.Intensity(null).Should().BeNull();
        WorkoutReviewFactsBuilder.Intensity(9m).Should().Be("High");
    }

    [Fact]
    public void Facts_ComparesVolumeOnlyWhenBothSessionsHaveLoad()
    {
        var current = Session(SessionStatus.Completed, Exercise(Set(1, 10, 50, null, true)));
        var previous = Session(SessionStatus.Completed, Exercise(Set(1, 10, 40, null, true)));
        var bodyweight = Session(SessionStatus.Completed, Exercise(Set(1, 10, null, null, true)));

        WorkoutReviewFactsBuilder.Build(current, previous, null, Info()).PreviousComparison!.ChangePercent.Should().Be(25m);
        WorkoutReviewFactsBuilder.Build(current, bodyweight, null, Info()).PreviousComparison.Should().BeNull();
    }

    [Fact]
    public async Task Generate_RejectsMissingAndIncompleteSessionsBeforeCallingTheModel()
    {
        var fixture = new Fixture(this);
        fixture.Workouts.GetSessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>()).Returns((SessionResponse?)null);
        (await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None)).Error.Code.Should().Be("fitness.not_found");

        fixture.Workouts.GetSessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>()).Returns(Session(SessionStatus.InProgress));
        (await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None)).Error.Code.Should().Be("ai.review_not_eligible");

        await fixture.Provider.DidNotReceive().CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>());
        await fixture.Reviews.DidNotReceive().AddAsync(Arg.Any<WorkoutReview>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Generate_StoresTheReviewAndLaterCallsReuseIt()
    {
        var fixture = new Fixture(this);
        var saved = fixture.CaptureAdded();

        var first = await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None);
        fixture.Reviews.GetBySessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>()).Returns(saved[0]);
        var second = await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        first.Value.Status.Should().Be("Generated");
        first.Value.Analysis!.Recommendations.Should().HaveCount(2);
        first.Value.Facts.SetsCompleted.Should().Be(1);
        saved[0].Status.Should().Be(WorkoutReviewStatus.Generated);
        saved[0].PromptVersion.Should().Be(FitnessPrompts.WorkoutReviewVersion);
        second.Value.Status.Should().Be("Generated");
        await fixture.Provider.Received(1).CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Generate_DoesNotStartASecondRequestWhileOneIsRunning()
    {
        var fixture = new Fixture(this);
        var running = WorkoutReview.Begin(Guid.NewGuid(), _userId, _tenantId, _sessionId, _now.AddSeconds(-20));
        fixture.Reviews.GetBySessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>()).Returns(running);

        var result = await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None);

        result.Value.Status.Should().Be("Generating");
        result.Value.Analysis.Should().BeNull();
        await fixture.Provider.DidNotReceive().CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Generate_ReturnsTheWinnerWhenAnotherRequestClaimsTheSessionFirst()
    {
        var fixture = new Fixture(this);
        var winner = WorkoutReview.Begin(Guid.NewGuid(), _userId, _tenantId, _sessionId, _now);
        fixture.Unit.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns<int>(_ => throw new InvalidOperationException("unique index"));
        fixture.Reviews.GetSnapshotBySessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>()).Returns(winner);

        var result = await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None);

        result.Value.Status.Should().Be("Generating");
        await fixture.Provider.DidNotReceive().CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Generate_MarksOnlyTheReviewFailedWhenTheProviderFailsThenAllowsRetry()
    {
        var fixture = new Fixture(this);
        var saved = fixture.CaptureAdded();
        fixture.Provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>()).Returns(new AiCompletionResult(false, null, 0, 0, "unavailable"));

        var failed = await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None);

        failed.Error.Code.Should().Be("ai.unavailable");
        saved[0].Status.Should().Be(WorkoutReviewStatus.Failed);
        saved[0].FailureCode.Should().Be("ai.unavailable");

        fixture.Reviews.GetBySessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>()).Returns(saved[0]);
        fixture.Provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>()).Returns(new AiCompletionResult(true, GoodJson, 10, 40, string.Empty, "Test", "test-model"));
        var retry = await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None);

        retry.Value.Status.Should().Be("Generated");
        saved[0].Status.Should().Be(WorkoutReviewStatus.Generated);
        await fixture.Workouts.DidNotReceive().AddSessionAsync(Arg.Any<WorkoutSession>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Generate_StoresNothingWhenTheModelReturnsUnusableOutput()
    {
        var fixture = new Fixture(this, "{}");
        var saved = fixture.CaptureAdded();

        var result = await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId), CancellationToken.None);

        result.Error.Code.Should().Be("ai.invalid_output");
        saved[0].Status.Should().Be(WorkoutReviewStatus.Failed);
        saved[0].ReviewJson.Should().BeNull();
    }

    [Fact]
    public async Task Regenerate_KeepsTheEarlierReviewWhenTheNewAttemptFails()
    {
        var fixture = new Fixture(this);
        var existing = WorkoutReview.Begin(Guid.NewGuid(), _userId, _tenantId, _sessionId, _now.AddDays(-1));
        existing.Complete(WorkoutReviewParser.Serialize(WorkoutReviewParser.Parse(GoodJson).Value), "v1", "Test", "m", 1, 1, _now.AddDays(-1));
        fixture.Reviews.GetBySessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>()).Returns(existing);
        fixture.Provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>()).Returns(new AiCompletionResult(false, null, 0, 0, "unavailable"));

        var result = await fixture.Handler.Handle(new GenerateWorkoutReviewCommand(_sessionId, true), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        existing.Status.Should().Be(WorkoutReviewStatus.Generated);
        existing.ReviewJson.Should().NotBeNull();
    }

    [Fact]
    public async Task Read_ReturnsNotGeneratedFactsAndNeverCallsTheModel()
    {
        var fixture = new Fixture(this);

        var result = await fixture.Handler.Handle(new GetWorkoutReviewQuery(_sessionId), CancellationToken.None);

        result.Value.Status.Should().Be(WorkoutReviewStates.NotGenerated);
        result.Value.Analysis.Should().BeNull();
        result.Value.Facts.SetsCompleted.Should().Be(1);
        await fixture.Provider.DidNotReceive().CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Latest_UsesTheNewestCompletedSessionAndReportsWhenThereIsNone()
    {
        var fixture = new Fixture(this);
        fixture.Workouts.ListSessionsAsync(_tenantId, _userId, SessionStatus.Completed, Arg.Any<PageQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PageResult<SessionResponse>([Session(SessionStatus.Completed)], 1, 1, 1));
        (await fixture.Handler.Handle(new GetLatestWorkoutReviewQuery(), CancellationToken.None)).Value.WorkoutSessionId.Should().Be(_sessionId);

        fixture.Workouts.ListSessionsAsync(_tenantId, _userId, SessionStatus.Completed, Arg.Any<PageQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PageResult<SessionResponse>([], 1, 1, 0));
        (await fixture.Handler.Handle(new GetLatestWorkoutReviewQuery(), CancellationToken.None)).Error.Code.Should().Be("ai.review_not_found");
    }

    [Fact]
    public async Task Handler_LoadsTheSessionOnlyForTheAuthenticatedUserAndTenant()
    {
        var fixture = new Fixture(this);

        await fixture.Handler.Handle(new GetWorkoutReviewQuery(_sessionId), CancellationToken.None);

        await fixture.Workouts.Received().GetSessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>());
        await fixture.Reviews.Received().GetSnapshotBySessionAsync(_tenantId, _userId, _sessionId, Arg.Any<CancellationToken>());
    }

    private IReadOnlyDictionary<Guid, ReviewExerciseInfo> Info() =>
        new Dictionary<Guid, ReviewExerciseInfo> { [_exerciseId] = new("Bench Press", "Chest") };

    private SessionExerciseResponse Exercise(params SetResponse[] sets) => new(Guid.NewGuid(), _exerciseId, 1, null, sets);

    private static SetResponse Set(int number, int? reps, decimal? weight, decimal? rpe, bool completed) =>
        new(Guid.NewGuid(), number, reps, weight, null, null, rpe, completed, null);

    private SessionResponse Session(SessionStatus status, params SessionExerciseResponse[] exercises) =>
        new(_sessionId, null, _dayId, _now.AddMinutes(-45), status == SessionStatus.Completed ? _now : null, status, status == SessionStatus.Completed ? 2700 : null, null, exercises.Length == 0 ? [Exercise(Set(1, 8, 40, null, true))] : exercises);

    private sealed class Fixture
    {
        public Fixture(WorkoutReviewTests test, string content = GoodJson)
        {
            Provider = Substitute.For<IAiProvider>();
            Provider.CompleteAsync(Arg.Any<AiCompletionRequest>(), Arg.Any<CancellationToken>()).Returns(new AiCompletionResult(true, content, 12, 60, string.Empty, "Test", "test-model"));
            Workouts = Substitute.For<IWorkoutRepository>();
            Workouts.GetSessionAsync(test._tenantId, test._userId, test._sessionId, Arg.Any<CancellationToken>()).Returns(test.Session(SessionStatus.Completed));
            Workouts.ListSessionsAsync(test._tenantId, test._userId, SessionStatus.Completed, Arg.Any<PageQuery>(), Arg.Any<CancellationToken>()).Returns(new PageResult<SessionResponse>([], 1, 50, 0));
            Reviews = Substitute.For<IWorkoutReviewRepository>();
            Unit = Substitute.For<IUnitOfWork>();
            Unit.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
            var fitness = Substitute.For<IFitnessRepository>();
            var guard = Substitute.For<IOperationGuard>();
            guard.AllowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
            var actor = Substitute.For<ICurrentActor>();
            actor.UserId.Returns(test._userId);
            actor.TenantId.Returns(test._tenantId);
            var limits = Substitute.For<IAiLimits>();
            limits.Provider.Returns("Test");
            limits.Model.Returns("test-model");
            limits.MaxTokens.Returns(800);
            var quota = Substitute.For<IAiQuotaService>();
            quota.AllowAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
            var clock = Substitute.For<IDateTimeProvider>();
            clock.UtcNow.Returns(test._now);
            Handler = new WorkoutReviewHandler(guard, actor, Provider, limits, quota, Substitute.For<IAiRepository>(), Workouts, Reviews, new WorkoutReviewContextLoader(Workouts, fitness), Substitute.For<IAuditLogRepository>(), Unit, clock, Substitute.For<IClientContext>());
        }

        public IAiProvider Provider { get; }

        public IWorkoutRepository Workouts { get; }

        public IWorkoutReviewRepository Reviews { get; }

        public IUnitOfWork Unit { get; }

        public WorkoutReviewHandler Handler { get; }

        public List<WorkoutReview> CaptureAdded()
        {
            var saved = new List<WorkoutReview>();
            Reviews.AddAsync(Arg.Do<WorkoutReview>(saved.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
            return saved;
        }
    }
}
