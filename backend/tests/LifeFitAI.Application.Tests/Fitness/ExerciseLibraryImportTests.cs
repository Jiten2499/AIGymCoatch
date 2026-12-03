using System.Text;
using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Fitness.ExerciseLibrary;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class ExerciseLibraryImportTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();

    [Fact]
    public async Task Parse_PackagedSeedFile_AllRecordsAreValid()
    {
        await using var stream = File.OpenRead(SeedPath());

        var parsed = await ExerciseLibraryParser.ParseAsync(stream, CancellationToken.None);

        parsed.IsSuccess.Should().BeTrue();
        parsed.Value.Entries.Should().HaveCount(109);
        parsed.Value.Entries.Where(entry => entry.Item is null).Should().BeEmpty();
        parsed.Value.Entries.Select(entry => entry.Item!.ExerciseType).Distinct().Should().BeEquivalentTo(
            new[] { ExerciseType.Strength, ExerciseType.Cardio, ExerciseType.HIIT, ExerciseType.Plyometrics, ExerciseType.Mobility, ExerciseType.Stretching });
        parsed.Value.Entries.Select(entry => entry.Item!.MuscleGroup).Should().Contain([MuscleGroup.Arms, MuscleGroup.FullBody]);
    }

    [Fact]
    public async Task Parse_Record_MapsEquipmentInstructionsAndPrescription()
    {
        var json = """
            { "exercises": [ {
              "name": "Test Move", "slug": "test-move", "muscleGroup": "Full Body", "type": "HIIT", "difficulty": "Beginner",
              "equipment": [], "description": "d", "instructions": ["One.", "Two."], "aliases": ["Alt", " alt "],
              "muscles": { "primary": ["A"], "secondary": ["B"], "supporting": ["C"] },
              "defaultPrescription": { "sets": 3, "reps": "8–12 each side", "restSeconds": 60 } } ] }
            """;

        var item = (await ExerciseLibraryParser.ParseAsync(Stream(json), CancellationToken.None)).Value.Entries.Single().Item!;

        item.MuscleGroup.Should().Be(MuscleGroup.FullBody);
        item.ExerciseType.Should().Be(ExerciseType.HIIT);
        item.Equipment.Should().Be("None");
        item.Instructions.Should().Be("One.\nTwo.");
        item.Aliases.Should().ContainSingle();
        item.Muscles.Select(muscle => muscle.Role).Should().Equal(ExerciseMuscleRole.Primary, ExerciseMuscleRole.Secondary, ExerciseMuscleRole.Supporting);
        item.Prescription.Should().Be(new SeedPrescription(3, "8–12 each side", null, null, 60));
    }

    [Fact]
    public async Task Parse_BadRecords_AreReportedInvalidWithoutStoppingTheFile()
    {
        var json = """
            { "exercises": [
              { "name": "Odd", "muscleGroup": "Wings", "type": "Strength", "difficulty": "Beginner" },
              { "muscleGroup": "Chest", "type": "Strength", "difficulty": "Beginner" },
              "not an object",
              { "name": "Good", "muscleGroup": "Chest", "type": "Strength", "difficulty": "Beginner" } ] }
            """;

        var entries = (await ExerciseLibraryParser.ParseAsync(Stream(json), CancellationToken.None)).Value.Entries;

        entries.Select(entry => entry.Item is null).Should().Equal(true, true, true, false);
        entries[0].InvalidReason.Should().Contain("Wings");
    }

    [Fact]
    public async Task Parse_NotAnExerciseList_IsRejected()
    {
        var parsed = await ExerciseLibraryParser.ParseAsync(Stream("{ \"hello\": 1 }"), CancellationToken.None);

        parsed.Error.Should().Be(ExerciseLibraryErrors.InvalidFile);
    }

    [Fact]
    public async Task Import_NotSuperAdmin_IsForbiddenAndReadsNothing()
    {
        var fake = new FakeLibrary(SmallCatalogue());
        var handler = Handler(fake, superAdmin: false);

        var result = await handler.Handle(new ImportExerciseLibraryCommand(Stream(Seed("Dead Bug")), false), CancellationToken.None);

        result.Error.Should().Be(IdentityErrors.Forbidden);
        fake.ListCalls.Should().Be(0);
        fake.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_DryRun_ReportsPlanAndWritesNothing()
    {
        var fake = new FakeLibrary(SmallCatalogue());

        var report = (await Handler(fake).Handle(new ImportExerciseLibraryCommand(Stream(Seed("Lat Pulldown", "Dead Bug")), true), CancellationToken.None)).Value;

        report.DryRun.Should().BeTrue();
        report.Total.Should().Be(2);
        report.InsertedCount.Should().Be(1);
        report.Inserted.Single().Id.Should().BeNull();
        report.SkippedCount.Should().Be(1);
        fake.Added.Should().BeEmpty();
        fake.SaveCalls.Should().Be(0);
    }

    [Fact]
    public async Task Import_RealRun_InsertsOnlyMissingSystemExercisesWithDetails()
    {
        var fake = new FakeLibrary(SmallCatalogue());
        var before = fake.Rows.ToArray();

        var report = (await Handler(fake).Handle(new ImportExerciseLibraryCommand(Stream(Seed("Lat Pulldown", "Dead Bug")), false), CancellationToken.None)).Value;

        report.InsertedCount.Should().Be(1);
        report.Skipped.Single().Matched.Name.Should().Be("Lat Pulldown");
        var added = fake.Added.Single();
        added.Exercise.IsSystem.Should().BeTrue();
        added.Exercise.IsActive.Should().BeTrue();
        added.Exercise.Name.Should().Be("Dead Bug");
        added.Exercise.VideoUrl.Should().BeNull();
        added.Aliases.Should().ContainSingle().Which.NormalizedAlias.Should().Be("dead bug alt");
        added.Targets.Should().HaveCount(2);
        added.Prescription.Should().NotBeNull();
        fake.Rows.Take(before.Length).Should().Equal(before);
        fake.SaveCalls.Should().Be(1);
    }

    [Fact]
    public async Task Import_SecondRun_InsertsZeroAndLeavesImportedRowsUnchanged()
    {
        var fake = new FakeLibrary(SmallCatalogue());
        var handler = Handler(fake);
        var payload = Seed("Dead Bug", "Bird Dog", "Lat Pulldown");
        var first = (await handler.Handle(new ImportExerciseLibraryCommand(Stream(payload), false), CancellationToken.None)).Value;
        var snapshot = fake.Added.Select(item => (item.Exercise.Id, item.Exercise.Name, item.Exercise.Slug, item.Exercise.Instructions, item.Exercise.Equipment, item.Aliases.Count)).ToArray();
        var rowsAfterFirst = fake.Rows.ToArray();

        var second = (await handler.Handle(new ImportExerciseLibraryCommand(Stream(payload), false), CancellationToken.None)).Value;

        first.InsertedCount.Should().Be(2);
        second.InsertedCount.Should().Be(0);
        second.SkippedCount.Should().Be(3);
        fake.Added.Should().HaveCount(2);
        fake.Rows.Should().Equal(rowsAfterFirst);
        fake.Added.Select(item => (item.Exercise.Id, item.Exercise.Name, item.Exercise.Slug, item.Exercise.Instructions, item.Exercise.Equipment, item.Aliases.Count)).Should().Equal(snapshot);
    }

    [Fact]
    public async Task Import_GenericName_IsReportedAmbiguousAndNotInserted()
    {
        var fake = new FakeLibrary(MatcherCatalogue());

        var report = (await Handler(fake).Handle(new ImportExerciseLibraryCommand(Stream(Seed("Deadlift")), false), CancellationToken.None)).Value;

        report.AmbiguousCount.Should().Be(1);
        report.Ambiguous.Single().Candidates.Should().HaveCountGreaterThan(1);
        report.InsertedCount.Should().Be(0);
        fake.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_DatabaseFailure_RollsBackAndReportsEveryPendingInsertAsFailed()
    {
        var fake = new FakeLibrary(SmallCatalogue()) { FailOnSave = true };

        var report = (await Handler(fake).Handle(new ImportExerciseLibraryCommand(Stream(Seed("Dead Bug", "Bird Dog")), false), CancellationToken.None)).Value;

        report.InsertedCount.Should().Be(0);
        report.FailedCount.Should().Be(2);
        report.Failed.Select(item => item.Name).Should().BeEquivalentTo("Dead Bug", "Bird Dog");
    }

    [Fact]
    public async Task Import_PackagedSeedAgainstExistingCatalogue_SkipsKnownExercisesAndInsertsTheRest()
    {
        var fake = new FakeLibrary(MatcherCatalogue());
        var seed = Substitute.For<IExerciseLibrarySeedSource>();
        seed.OpenPackagedSeed().Returns(_ => File.OpenRead(SeedPath()));
        var handler = Handler(fake, seed: seed);

        var report = (await handler.Handle(new ImportExerciseLibraryCommand(null, false), CancellationToken.None)).Value;

        report.Source.Should().Be("Packaged seed");
        report.InvalidCount.Should().Be(0);
        report.FailedCount.Should().Be(0);
        (report.InsertedCount + report.SkippedCount + report.AmbiguousCount).Should().Be(109);
        report.Skipped.Select(item => item.Name).Should().Contain(
            ["Lat Pulldown", "Pec Fly (Machine Chest Fly)", "Barbell Bench Press", "Romanian Deadlift (RDL)", "Conventional Barbell Deadlift", "Face Pull", "Burpee", "Bodyweight Squat"]);
        report.Inserted.Select(item => item.Name).Should().Contain(["Incline Barbell Bench Press", "Side Plank"]);
        fake.Added.Select(item => item.Exercise.Name).Should().OnlyHaveUniqueItems();

        var second = (await handler.Handle(new ImportExerciseLibraryCommand(null, false), CancellationToken.None)).Value;
        second.InsertedCount.Should().Be(0);
    }

    [Fact]
    public async Task Import_PackagedSeedMissing_ReturnsSeedMissing()
    {
        var seed = Substitute.For<IExerciseLibrarySeedSource>();
        seed.OpenPackagedSeed().Returns((Stream?)null);

        var result = await Handler(new FakeLibrary([]), seed: seed).Handle(new ImportExerciseLibraryCommand(null, true), CancellationToken.None);

        result.Error.Should().Be(ExerciseLibraryErrors.SeedMissing);
    }

    private ImportExerciseLibraryCommandHandler Handler(FakeLibrary library, bool superAdmin = true, IExerciseLibrarySeedSource? seed = null)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(_userId);
        actor.TenantId.Returns(_tenantId);
        var roles = Substitute.For<IRoleRepository>();
        roles.GetRoleNamesAsync(_userId, _tenantId, Arg.Any<CancellationToken>()).Returns(superAdmin ? new[] { RoleNames.SuperAdmin } : new[] { RoleNames.GymOwner });
        var permissions = Substitute.For<IPermissionService>();
        permissions.HasPermissionAsync(_userId, _tenantId, PermissionCodes.PlatformAdmin, Arg.Any<CancellationToken>()).Returns(superAdmin);
        return new ImportExerciseLibraryCommandHandler(actor, roles, permissions, library, seed ?? Substitute.For<IExerciseLibrarySeedSource>(), library.UnitOfWork(), NullLogger<ImportExerciseLibraryCommandHandler>.Instance);
    }

    private static MemoryStream Stream(string json) => new(Encoding.UTF8.GetBytes(json));

    private static string Seed(params string[] names)
    {
        var rows = names.Select(name => $$"""
            { "name": "{{name}}", "slug": "{{ExerciseNameNormalizer.Slugify(name)}}", "muscleGroup": "Core", "type": "Strength", "difficulty": "Beginner",
              "equipment": ["Mat"], "description": "d", "instructions": ["Step."], "aliases": ["{{name}} Alt"],
              "muscles": { "primary": ["Rectus abdominis"], "secondary": ["Obliques"], "supporting": [] },
              "defaultPrescription": { "sets": 3, "reps": "8-12", "restSeconds": 60 } }
            """);
        return "{ \"exercises\": [" + string.Join(',', rows) + "] }";
    }

    private static string SeedPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "database", "seed", "growfit_common_exercise_seed_library.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("The packaged exercise seed was not found.");
    }

    private static IReadOnlyList<CatalogueEntry> SmallCatalogue() =>
        [new CatalogueEntry(Guid.NewGuid(), "Lat Pulldown", null, MatchScopes.Custom, []), new CatalogueEntry(Guid.NewGuid(), "Plank", null, MatchScopes.System, [])];

    private static IReadOnlyList<CatalogueEntry> MatcherCatalogue() => ExerciseLibraryMatcherTests.Catalogue();

    private sealed record AddedRow(Exercise Exercise, IReadOnlyList<ExerciseAlias> Aliases, IReadOnlyList<ExerciseMuscleTarget> Targets, ExerciseDefaultPrescription? Prescription);

    private sealed class FakeLibrary : IExerciseLibraryRepository
    {
        private readonly List<CatalogueEntry> _rows;

        public FakeLibrary(IEnumerable<CatalogueEntry> rows) => _rows = rows.ToList();

        public IReadOnlyList<CatalogueEntry> Rows => _rows;

        public List<AddedRow> Added { get; } = [];

        public int ListCalls { get; private set; }

        public int SaveCalls { get; private set; }

        public bool FailOnSave { get; init; }

        public Task<IReadOnlyList<CatalogueEntry>> ListCatalogueAsync(CancellationToken cancellationToken)
        {
            ListCalls++;
            return Task.FromResult<IReadOnlyList<CatalogueEntry>>(_rows.ToArray());
        }

        public Task AddAsync(Exercise exercise, IReadOnlyList<ExerciseAlias> aliases, IReadOnlyList<ExerciseMuscleTarget> targets, ExerciseDefaultPrescription? prescription, CancellationToken cancellationToken)
        {
            _pending.Add(new AddedRow(exercise, aliases, targets, prescription));
            return Task.CompletedTask;
        }

        private readonly List<AddedRow> _pending = [];

        public IUnitOfWork UnitOfWork()
        {
            var unit = Substitute.For<IUnitOfWork>();
            unit.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            {
                SaveCalls++;
                if (FailOnSave)
                {
                    _pending.Clear();
                    throw new InvalidOperationException("simulated unique index violation");
                }

                foreach (var row in _pending)
                {
                    Added.Add(row);
                    _rows.Add(new CatalogueEntry(row.Exercise.Id, row.Exercise.Name, row.Exercise.Slug, MatchScopes.System, row.Aliases.Select(alias => alias.Alias).ToArray()));
                }

                _pending.Clear();
                return Task.FromResult(_rows.Count);
            });
            unit.ExecuteInTransactionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
                .Returns(call => call.Arg<Func<CancellationToken, Task>>()(call.Arg<CancellationToken>()));
            return unit;
        }
    }
}
