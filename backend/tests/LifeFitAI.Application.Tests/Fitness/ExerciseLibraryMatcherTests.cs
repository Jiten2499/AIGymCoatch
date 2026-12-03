using FluentAssertions;
using LifeFitAI.Application.Fitness.ExerciseLibrary;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class ExerciseLibraryMatcherTests
{
    [Theory]
    [InlineData("  Push-Up!! ", "push up")]
    [InlineData("Child's Pose", "childs pose")]
    [InlineData("Lat   Pull-Down", "lat pull down")]
    [InlineData("Café Press", "cafe press")]
    public void Normalize_PunctuationCaseAndSpacing_ReturnsStoredForm(string raw, string expected) =>
        ExerciseNameNormalizer.Normalize(raw).Should().Be(expected);

    [Fact]
    public void MatchKey_PluralAndPossessiveForms_AreEqual()
    {
        ExerciseNameNormalizer.MatchKey("Triceps Pushdown").Should().Be(ExerciseNameNormalizer.MatchKey("Tricep Pushdown"));
        ExerciseNameNormalizer.MatchKey("Jumping Jacks").Should().Be(ExerciseNameNormalizer.MatchKey("Jumping Jack"));
        ExerciseNameNormalizer.MatchKey("Child's Pose").Should().Be(ExerciseNameNormalizer.MatchKey("Child Pose"));
        ExerciseNameNormalizer.MatchKey("Overhead Press").Should().Be("overhead press");
    }

    [Fact]
    public void TokenSetKey_WordOrder_IsIgnored() =>
        ExerciseNameNormalizer.TokenSetKey("Bench Press Barbell").Should().Be(ExerciseNameNormalizer.TokenSetKey("Barbell Bench Press"));

    [Fact]
    public void Variants_Parenthetical_ReturnsFullBaseAndInnerText() =>
        ExerciseNameNormalizer.Variants("Pec Fly (Machine Chest Fly)")
            .Should().BeEquivalentTo("pec fly machine chest fly", "pec fly", "machine chest fly");

    [Fact]
    public void Classify_ExistingLatPulldown_IsSkippedByName()
    {
        var outcome = Matcher().Classify("Lat Pulldown", "lat-pulldown", ["Lat Pull Down"]);

        outcome.Kind.Should().Be(MatchKind.Skip);
        outcome.Reason.Should().Be("Name");
        outcome.Matches.Should().ContainSingle().Which.Name.Should().Be("Lat Pulldown");
    }

    [Fact]
    public void Classify_PecFlyAlias_MatchesMachineChestFlyAndSkips()
    {
        var byAlias = Matcher().Classify("Pec Deck Fly", "pec-deck-fly", ["Pec Fly"]);
        var byName = Matcher().Classify("Pec Fly", "pec-fly", []);

        byAlias.Kind.Should().Be(MatchKind.Skip);
        byAlias.Matches.Single().Name.Should().Be("Pec Fly (Machine Chest Fly)");
        byName.Kind.Should().Be(MatchKind.Skip);
        byName.Matches.Single().Name.Should().Be("Pec Fly (Machine Chest Fly)");
    }

    [Fact]
    public void Classify_GenericDeadlift_IsAmbiguousAndNeverMerged()
    {
        var outcome = Matcher().Classify("Deadlift", "deadlift", []);

        outcome.Kind.Should().Be(MatchKind.Ambiguous);
        outcome.Matches.Select(match => match.Name).Should().BeEquivalentTo(
            "Conventional Barbell Deadlift",
            "Romanian Deadlift",
            "Romanian Deadlift (RDL)",
            "Sumo Deadlift");
    }

    [Fact]
    public void Classify_GenericNameWithOneBroaderExercise_IsInserted()
    {
        var matcher = new ExerciseLibraryMatcher([Entry("Back Squat", MatchScopes.System)]);

        matcher.Classify("Squat", "squat", []).Kind.Should().Be(MatchKind.Insert);
    }

    [Fact]
    public void Classify_RdlExactNameExists_IsSkippedWithoutTouchingTheSystemRow()
    {
        var outcome = Matcher().Classify("Romanian Deadlift (RDL)", "romanian-deadlift-rdl", ["Romanian Deadlift", "RDL"]);

        outcome.Kind.Should().Be(MatchKind.Skip);
        outcome.Matches.Single().Name.Should().Be("Romanian Deadlift (RDL)");
        outcome.Matches.Single().Scope.Should().Be(MatchScopes.Custom);
    }

    [Theory]
    [InlineData("Incline Barbell Bench Press", "Incline Bench Press")]
    [InlineData("Side Plank", null)]
    [InlineData("Kneeling Hip Flexor Stretch", null)]
    public void Classify_NewMovement_IsInserted(string name, string? alias)
    {
        var outcome = Matcher().Classify(name, ExerciseNameNormalizer.Slugify(name), alias is null ? [] : [alias]);

        outcome.Kind.Should().Be(MatchKind.Insert);
    }

    [Theory]
    [InlineData("Front Plank", "Plank", "Plank")]
    [InlineData("Cable Triceps Pushdown", "Triceps Pushdown", "Tricep Pushdown")]
    [InlineData("Standing Barbell Overhead Press", "Overhead Press", "Overhead Press")]
    [InlineData("Face Pull", "Cable Rope Face Pull", "Face Pull (Cable Rope Face Pull)")]
    public void Classify_AliasMatchesExistingName_IsSkipped(string name, string alias, string existing)
    {
        var outcome = Matcher().Classify(name, ExerciseNameNormalizer.Slugify(name), [alias]);

        outcome.Kind.Should().Be(MatchKind.Skip);
        outcome.Matches.Single().Name.Should().Be(existing);
    }

    [Fact]
    public void Classify_ReorderedWords_MatchesBySingleTokenSet()
    {
        var outcome = Matcher().Classify("Bench Press Barbell", "bench-press-barbell", []);

        outcome.Kind.Should().Be(MatchKind.Skip);
        outcome.Reason.Should().Be("Token set");
    }

    [Fact]
    public void Classify_KnownSynonym_MatchesBentOverRow()
    {
        var outcome = Matcher().Classify("Bent-Over Barbell Row", "bent-over-barbell-row", []);

        outcome.Kind.Should().Be(MatchKind.Skip);
        outcome.Reason.Should().Be("Known synonym");
        outcome.Matches.Single().Name.Should().Be("Bent Over Row");
    }

    [Fact]
    public void Classify_TwoExistingExercisesWithSameName_IsAmbiguous()
    {
        var matcher = new ExerciseLibraryMatcher([Entry("Burpee", MatchScopes.System), Entry("Burpee", MatchScopes.Custom)]);

        var outcome = matcher.Classify("Burpee", "burpee", []);

        outcome.Kind.Should().Be(MatchKind.Ambiguous);
        outcome.Matches.Should().HaveCount(2);
    }

    [Fact]
    public void Classify_StoredAliasOnExistingExercise_MatchesIncomingName()
    {
        var existing = new CatalogueEntry(Guid.NewGuid(), "Machine Chest Press", null, MatchScopes.System, ["Seated Chest Press"]);

        new ExerciseLibraryMatcher([existing]).Classify("Seated Chest Press", "seated-chest-press", []).Kind.Should().Be(MatchKind.Skip);
    }

    [Fact]
    public void Classify_ExistingSlug_IsSkippedBySlug()
    {
        var existing = new CatalogueEntry(Guid.NewGuid(), "Totally Different Name", "goblet-squat", MatchScopes.System, []);

        var outcome = new ExerciseLibraryMatcher([existing]).Classify("Goblet Squat", "goblet-squat", []);

        outcome.Kind.Should().Be(MatchKind.Skip);
        outcome.Reason.Should().Be("Slug");
    }

    [Fact]
    public void Classify_RepeatedRecordInSameFile_IsSkippedAfterRegister()
    {
        var matcher = new ExerciseLibraryMatcher([]);
        matcher.Classify("Dead Bug", "dead-bug", []).Kind.Should().Be(MatchKind.Insert);
        matcher.Register(new CatalogueEntry(Guid.NewGuid(), "Dead Bug", "dead-bug", MatchScopes.ThisImport, []));

        var second = matcher.Classify("Dead Bug", "dead-bug-2", []);

        second.Kind.Should().Be(MatchKind.Skip);
        second.Matches.Single().Scope.Should().Be(MatchScopes.ThisImport);
        second.Matches.Single().Id.Should().BeNull();
    }

    [Theory]
    [InlineData("Full Body", MuscleGroup.FullBody)]
    [InlineData("Arms", MuscleGroup.Arms)]
    [InlineData("Chest", MuscleGroup.Chest)]
    [InlineData("Legs", MuscleGroup.Legs)]
    public void TryMuscleGroup_SeedValues_MapToEnum(string raw, MuscleGroup expected)
    {
        ExerciseCatalogMapping.TryMuscleGroup(raw, out var group).Should().BeTrue();
        group.Should().Be(expected);
    }

    [Theory]
    [InlineData("Strength", ExerciseType.Strength)]
    [InlineData("Cardio", ExerciseType.Cardio)]
    [InlineData("HIIT", ExerciseType.HIIT)]
    [InlineData("Plyometrics", ExerciseType.Plyometrics)]
    [InlineData("Mobility", ExerciseType.Mobility)]
    [InlineData("Stretching", ExerciseType.Stretching)]
    public void TryExerciseType_SeedValues_MapToEnumWithoutMisclassifying(string raw, ExerciseType expected)
    {
        ExerciseCatalogMapping.TryExerciseType(raw, out var type).Should().BeTrue();
        type.Should().Be(expected);
    }

    [Fact]
    public void TryMuscleGroup_UnknownValue_IsRejected() =>
        ExerciseCatalogMapping.TryMuscleGroup("Wings", out _).Should().BeFalse();

    private static ExerciseLibraryMatcher Matcher() => new(Catalogue());

    private static CatalogueEntry Entry(string name, string scope) => new(Guid.NewGuid(), name, null, scope, []);

    /// <summary>The live LocalDB catalogue before the import, plus a sumo deadlift so a generic name has several candidates.</summary>
    internal static IReadOnlyList<CatalogueEntry> Catalogue() =>
    [
        Entry("Back Squat", MatchScopes.System),
        Entry("Barbell Bench Press", MatchScopes.System),
        Entry("Bent Over Row", MatchScopes.System),
        Entry("Bodyweight Squat", MatchScopes.System),
        Entry("Burpee", MatchScopes.System),
        Entry("Conventional Barbell Deadlift", MatchScopes.Custom),
        Entry("Dumbbell Curl", MatchScopes.System),
        Entry("Face Pull (Cable Rope Face Pull)", MatchScopes.Custom),
        Entry("Hip Flexor Stretch", MatchScopes.System),
        Entry("Lat Pulldown", MatchScopes.Custom),
        Entry("Overhead Press", MatchScopes.System),
        Entry("Pec Fly (Machine Chest Fly)", MatchScopes.Custom),
        Entry("Plank", MatchScopes.System),
        Entry("Romanian Deadlift", MatchScopes.System),
        Entry("Romanian Deadlift (RDL)", MatchScopes.Custom),
        Entry("Sumo Deadlift", MatchScopes.System),
        Entry("Treadmill Run", MatchScopes.System),
        Entry("Tricep Pushdown", MatchScopes.System),
    ];
}
