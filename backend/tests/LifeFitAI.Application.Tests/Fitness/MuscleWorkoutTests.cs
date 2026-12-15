using FluentAssertions;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Ai;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class MuscleWorkoutTests
{
    private static readonly Guid BenchId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid RowId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CurlId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public void Anatomical_names_map_to_existing_muscle_ids()
    {
        MuscleRegionMap.FromAnatomicalName("Pectoralis major").Should().Be("chest");
        MuscleRegionMap.FromAnatomicalName("Latissimus dorsi").Should().Be("lats");
        MuscleRegionMap.FromAnatomicalName("Posterior deltoid").Should().Be("shoulders");
        MuscleRegionMap.FromAnatomicalName("Gastrocnemius").Should().Be("calves");
        MuscleRegionMap.FromAnatomicalName("Adductor magnus").Should().Be("adductors");
        MuscleRegionMap.FromAnatomicalName("Hip flexors").Should().Be("hip_flexors");
        MuscleRegionMap.FromAnatomicalName("Iliopsoas").Should().Be("hip_flexors");
        MuscleRegionMap.FromAnatomicalName("Tensor fasciae latae").Should().Be("abductors");
        MuscleRegionMap.IsSelectable("adductors").Should().BeTrue();
        MuscleRegionMap.IsSelectable("abductors").Should().BeTrue();
        MuscleRegionMap.IsSelectable("hip_flexors").Should().BeTrue();
        MuscleRegionMap.FromAnatomicalName("not a muscle").Should().BeNull();
        MuscleRegionMap.IsSelectable("left_chest").Should().BeFalse();
    }

    [Fact]
    public void Matching_prefers_primary_targets_and_filters_equipment_and_level()
    {
        var exercises = new[]
        {
            Exercise(BenchId, "Barbell Bench Press", "Chest", "Barbell, Bench", "Intermediate", [("Primary", "Pectoralis major"), ("Secondary", "Triceps brachii")]),
            Exercise(RowId, "Seated Row", "Back", "Cable", "Beginner", [("Primary", "Latissimus dorsi")]),
            Exercise(CurlId, "Barbell Curl", "Biceps", "Barbell", "Advanced", [("Primary", "Biceps brachii")]),
        };

        var match = MuscleWorkoutMatcher.Match(exercises, ["chest", "triceps"], ["Barbell"], "Intermediate", []);

        match.Primary.Select(item => item.Name).Should().Equal("Barbell Bench Press");
        match.Secondary.Should().BeEmpty();
        match.UnsupportedMuscles.Should().BeEmpty();
        MuscleWorkoutMatcher.Match(exercises, ["chest"], ["Cable"], "Intermediate", []).Primary.Should().BeEmpty();
        MuscleWorkoutMatcher.Match(exercises, ["biceps"], [], "Intermediate", []).Primary.Should().BeEmpty();
    }

    [Fact]
    public void Coarse_group_is_used_only_when_the_exercise_has_no_mapped_targets()
    {
        var exercise = Exercise(BenchId, "Push-up", "Chest", "None", "Beginner", []);
        var match = MuscleWorkoutMatcher.Match([exercise], ["chest"], ["Bodyweight"], "Beginner", []);
        match.Primary.Should().ContainSingle();
        match.Primary[0].PrimaryMatch.Should().BeTrue();
    }

    [Fact]
    public void Parser_keeps_catalogue_ids_and_drops_invented_or_duplicate_exercises()
    {
        var allowed = new Dictionary<Guid, MuscleMatchExercise>
        {
            [BenchId] = new(BenchId, "Barbell Bench Press", "Chest", "Barbell", "Intermediate", true, ["chest"]),
        };
        var names = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase) { ["Barbell Bench Press"] = BenchId };
        var json = $$"""
            {"title":"Chest focus","description":"Pressing work.","exercises":[
              {"exerciseId":"{{BenchId}}","sets":3,"reps":8,"restSeconds":90,"notes":"Control the bar"},
              {"exerciseId":"{{BenchId}}","sets":3,"reps":8,"restSeconds":90},
              {"exerciseId":"dddddddd-dddd-dddd-dddd-dddddddddddd","sets":3,"reps":8,"restSeconds":90},
              {"name":"Invented Fly","sets":3,"reps":12,"restSeconds":60}
            ]}
            """;

        var parsed = MuscleWorkoutParser.Parse(json, allowed, names, 8);

        parsed.IsSuccess.Should().BeTrue();
        parsed.Value.Exercises.Should().ContainSingle();
        parsed.Value.Exercises[0].ExerciseId.Should().Be(BenchId);
        parsed.Value.Exercises[0].Sets.Should().Be(3);
        MuscleWorkoutParser.Parse("not json", allowed, names, 8).IsFailure.Should().BeTrue();
        MuscleWorkoutParser.Parse("""{"title":"Empty","exercises":[]}""", allowed, names, 8).IsFailure.Should().BeTrue();
        var pascal = $$"""{"Title":"Chest focus","Exercises":[{"ExerciseId":"{{BenchId}}","Sets":4,"Reps":6}]}""";
        MuscleWorkoutParser.Parse(pascal, allowed, names, 8).Value.Exercises[0].Sets.Should().Be(4);
        var missingNumbers = $$"""{"title":"Chest focus","exercises":[{"exerciseId":"{{BenchId}}","sets":null,"reps":null,"durationSeconds":null,"restSeconds":null}]}""";
        var recovered = MuscleWorkoutParser.Parse(missingNumbers, allowed, names, 8);
        recovered.IsSuccess.Should().BeTrue();
        recovered.Value.Exercises[0].Sets.Should().Be(3);
        recovered.Value.Exercises[0].Reps.Should().Be(10);
    }

    [Fact]
    public void Library_workout_uses_only_supplied_catalogue_exercises()
    {
        var candidates = new[]
        {
            new MuscleMatchExercise(BenchId, "Barbell Bench Press", "Chest", "Barbell", "Intermediate", true, ["chest"]),
            new MuscleMatchExercise(RowId, "Seated Row", "Back", "Cable", "Beginner", true, ["lats"]),
        };
        var draft = MuscleWorkoutComposer.Compose("MuscleGain", "Intermediate", 15, ["chest", "lats"], candidates, null);
        draft.Exercises.Select(item => item.ExerciseId).Should().Equal(BenchId, RowId);
        draft.Exercises.Should().HaveCountLessThanOrEqualTo(4);
        draft.Warning.Should().Be(MuscleWorkoutComposer.LibraryWarning);
    }

    [Fact]
    public void Prompt_keeps_the_json_shape_when_the_catalogue_is_long()
    {
        var catalogue = Enumerable.Range(0, 80).Select(index => new MuscleMatchExercise(Guid.NewGuid(), $"Exercise {index} with a long descriptive name", "Chest", "Barbell", "Intermediate", true, ["chest"])).ToArray();
        var prompt = FitnessPrompts.MuscleWorkout("MuscleGain", "Intermediate", 45, ["chest"], catalogue, null);
        prompt.Should().Contain("\"exerciseId\":\"guid\"");
        prompt.Length.Should().BeLessThanOrEqualTo(4000);
    }

    [Fact]
    public void Prompt_lists_only_supplied_catalogue_ids()
    {
        var catalogue = new MuscleMatchExercise(BenchId, "Barbell Bench Press", "Chest", "Barbell", "Intermediate", true, ["chest"]);
        var prompt = FitnessPrompts.MuscleWorkout("MuscleGain", "Intermediate", 45, ["chest"], [catalogue], null);
        prompt.Should().Contain(BenchId.ToString());
        prompt.Should().Contain("Barbell Bench Press");
        prompt.Should().NotContain("Invented");
    }

    private static CatalogMuscleExercise Exercise(Guid id, string name, string group, string equipment, string difficulty, (string Role, string Name)[] targets) =>
        new(id, name, group, equipment, difficulty, "Strength", targets.Select(target => new CatalogMuscleTarget(target.Role, target.Name)).ToArray());
}
