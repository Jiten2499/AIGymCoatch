using System.Text.Json;
using LifeFitAI.SharedKernel.Results;
using LifeFitAI.Application.Fitness;

namespace LifeFitAI.Application.Fitness.Ai;

public sealed record MuscleWorkoutDraftExercise(Guid ExerciseId, int Sets, int? Reps, int? DurationSeconds, int RestSeconds, string? Notes);

public sealed record MuscleWorkoutDraft(string Title, string Description, string? Warning, IReadOnlyList<MuscleWorkoutDraftExercise> Exercises);

public static class MuscleWorkoutParser
{
    public static Result<MuscleWorkoutDraft> Parse(string? content, IReadOnlyDictionary<Guid, MuscleMatchExercise> allowed, IReadOnlyDictionary<string, Guid> names, int maxExercises)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return Result.Failure<MuscleWorkoutDraft>(AiErrors.InvalidOutput);
        }

        var text = content.Trim();
        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');
            text = start >= 0 && end > start ? text[start..(end + 1)] : text;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            return Result.Failure<MuscleWorkoutDraft>(AiErrors.InvalidOutput);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Result.Failure<MuscleWorkoutDraft>(AiErrors.InvalidOutput);
            }

            var title = Text(document.RootElement, "title");
            var description = Text(document.RootElement, "description");
            var warning = Text(document.RootElement, "warning");
            if (!TryProperty(document.RootElement, "exercises", out var exercises) || exercises.ValueKind != JsonValueKind.Array)
            {
                return Result.Failure<MuscleWorkoutDraft>(AiErrors.InvalidOutput);
            }

            var chosen = new List<MuscleWorkoutDraftExercise>();
            var seen = new HashSet<Guid>();
            foreach (var item in exercises.EnumerateArray())
            {
                if (chosen.Count >= maxExercises || !TryExercise(item, allowed, names, out var exercise) || !seen.Add(exercise.ExerciseId))
                {
                    continue;
                }

                chosen.Add(exercise);
            }

            if (chosen.Count == 0 || string.IsNullOrWhiteSpace(title))
            {
                return Result.Failure<MuscleWorkoutDraft>(AiErrors.InvalidOutput);
            }

            return Result.Success(new MuscleWorkoutDraft(title.Trim(), description?.Trim() ?? string.Empty, string.IsNullOrWhiteSpace(warning) ? null : warning.Trim(), chosen));
        }
    }

    private static bool TryExercise(JsonElement item, IReadOnlyDictionary<Guid, MuscleMatchExercise> allowed, IReadOnlyDictionary<string, Guid> names, out MuscleWorkoutDraftExercise exercise)
    {
        exercise = null!;
        if (item.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        Guid id = Guid.Empty;
        var rawId = Text(item, "exerciseId");
        if (rawId is null || !Guid.TryParse(rawId, out id))
        {
            var name = Text(item, "name");
            if (name is null || !names.TryGetValue(name, out id))
            {
                return false;
            }
        }

        if (!allowed.ContainsKey(id))
        {
            return false;
        }

        var sets = Int(item, "sets") is >= 1 and <= 8 ? Int(item, "sets")!.Value : 3;
        var reps = Int(item, "reps");
        if (reps is null && Text(item, "reps") is { } range)
        {
            var digits = new string(range.TakeWhile(character => char.IsDigit(character) || character == ' ').ToArray());
            if (int.TryParse(digits.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(), out var parsed))
            {
                reps = parsed;
            }
        }

        reps = reps is >= 1 and <= 30 ? reps : null;
        var duration = Int(item, "durationSeconds") is >= 10 and <= 3600 ? Int(item, "durationSeconds") : null;
        if (reps is null && duration is null)
        {
            reps = 10;
        }

        var rest = Int(item, "restSeconds") is >= 15 and <= 300 ? Int(item, "restSeconds")!.Value : 75;
        exercise = new MuscleWorkoutDraftExercise(id, sets, reps, duration, rest, Text(item, "notes"));
        return true;
    }

    private static string? Text(JsonElement element, string name)
    {
        if (!TryProperty(element, name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ValueKind is JsonValueKind.Object or JsonValueKind.Array ? value.GetRawText() : null;
    }

    private static int? Int(JsonElement element, string name)
    {
        if (!TryProperty(element, name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var parsed))
        {
            return parsed;
        }

        if (value.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        if (value.TryGetInt32(out var number))
        {
            return number;
        }

        return value.TryGetDouble(out var fractional) ? (int)fractional : null;
    }

    private static bool TryProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.TryGetProperty(name, out value))
        {
            return true;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
