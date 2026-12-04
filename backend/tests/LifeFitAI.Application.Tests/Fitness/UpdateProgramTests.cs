using FluentAssertions;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Workout;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class UpdateProgramTests
{
    private readonly Guid _tenant = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2");
    private readonly Guid _user = Guid.Parse("cccccccc-cccc-4ccc-8ccc-ccccccccccc2");
    private readonly Guid _other = Guid.Parse("dddddddd-dddd-4ddd-8ddd-ddddddddddd2");

    [Fact]
    public async Task Owner_CanReplaceDaysAndExercises()
    {
        await using var db = CreateDb();
        var exerciseId = Guid.NewGuid();
        var addedId = Guid.NewGuid();
        db.Exercises.Add(Exercise.CreateCustom(exerciseId, _tenant, "Squat", null, null, MuscleGroup.Legs, "Barbell", ExerciseType.Strength, WorkoutDifficulty.Intermediate));
        db.Exercises.Add(Exercise.CreateCustom(addedId, _tenant, "Lunges", null, null, MuscleGroup.Legs, "Dumbbell", ExerciseType.Strength, WorkoutDifficulty.Beginner));
        var program = WorkoutProgram.Create(Guid.NewGuid(), _tenant, _user, "AI Plan", "Week one", FitnessGoalType.Strength, WorkoutDifficulty.Intermediate, 4, 3);
        var day = WorkoutProgramDay.Create(Guid.NewGuid(), program.Id, 1, "Day 1", null, false);
        db.WorkoutPrograms.Add(program);
        db.WorkoutProgramDays.Add(day);
        db.WorkoutProgramExercises.Add(WorkoutProgramExercise.Create(Guid.NewGuid(), day.Id, exerciseId, 1, 3, 8, null, null, 60m, 90, null));
        await db.SaveChangesAsync();

        var handler = Handler(db, _user);
        var updated = await handler.Handle(
            new UpdateProgramCommand(
                program.Id,
                "Edited Plan",
                "Personal notes",
                FitnessGoalType.Strength,
                WorkoutDifficulty.Advanced,
                4,
                4,
                [
                    new ProgramDayInput(
                        1,
                        "Legs",
                        null,
                        false,
                        [
                            new ProgramExerciseInput(exerciseId, 4, 6, null, null, 80m, 120, "Slow"),
                            new ProgramExerciseInput(addedId, 3, 10, null, null, 20m, 60, null),
                        ]),
                    new ProgramDayInput(2, "Rest", null, true, []),
                ]),
            CancellationToken.None);

        updated.IsSuccess.Should().BeTrue();
        updated.Value.Name.Should().Be("Edited Plan");
        updated.Value.Difficulty.Should().Be(WorkoutDifficulty.Advanced);
        updated.Value.Days.Should().HaveCount(2);
        updated.Value.Days.Single(item => !item.RestDay).Exercises.Should().HaveCount(2);
    }

    [Fact]
    public async Task NonOwner_CannotUpdateSharedOrForeignProgram()
    {
        await using var db = CreateDb();
        var exerciseId = Guid.NewGuid();
        db.Exercises.Add(Exercise.CreateCustom(exerciseId, _tenant, "Squat", null, null, MuscleGroup.Legs, "Barbell", ExerciseType.Strength, WorkoutDifficulty.Intermediate));
        var ownedByOther = WorkoutProgram.Create(Guid.NewGuid(), _tenant, _other, "Other", null, FitnessGoalType.Strength, WorkoutDifficulty.Beginner, 2, 2);
        db.WorkoutPrograms.Add(ownedByOther);
        await db.SaveChangesAsync();

        var handler = Handler(db, _user);
        var result = await handler.Handle(
            new UpdateProgramCommand(
                ownedByOther.Id,
                "Hack",
                null,
                FitnessGoalType.Strength,
                WorkoutDifficulty.Beginner,
                2,
                2,
                [new ProgramDayInput(1, "Day", null, true, [])]),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(FitnessErrors.NotFound.Code);
    }

    private UpdateProgramCommandHandler Handler(ApplicationDbContext db, Guid userId)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.TenantId.Returns(_tenant);
        actor.UserId.Returns(userId);
        var guard = Substitute.For<IOperationGuard>();
        guard.AllowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc));
        return new UpdateProgramCommandHandler(guard, actor, new FitnessRepository(db), new WorkoutRepository(db), new Unit(db), clock);
    }

    private static ApplicationDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(new RowVersionInterceptor())
            .Options;
        return new ApplicationDbContext(options);
    }

    private sealed class Unit : IUnitOfWork
    {
        private readonly ApplicationDbContext _db;
        public Unit(ApplicationDbContext db) => _db = db;
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => _db.SaveChangesAsync(cancellationToken);
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default) => action(cancellationToken);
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
