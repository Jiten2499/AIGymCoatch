using System.Text.Json;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Fitness.Ai;

/// <summary>
/// Validates raw model output before it is stored. Unknown fields are ignored, oversized text is trimmed, unsafe or
/// off-schema items are dropped, and a response with no usable content is rejected. Nothing the model returns is
/// trusted as a measurement; only text sections are kept.
/// </summary>
public static class WorkoutReviewParser
{
    public static readonly string[] Categories = ["Progression", "ExerciseSelection", "FocusArea", "Recovery", "Consistency", "MuscleBalance"];

    private const int MaxSummary = 500;
    private const int MaxItem = 300;
    private const int MaxTitle = 80;
    private const int MaxDescription = 400;
    private const int MaxList = 5;
    private const int MaxRecommendations = 4;

    private static readonly JsonSerializerOptions StoreOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    public static Result<WorkoutReviewAnalysis> Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Result.Failure<WorkoutReviewAnalysis>(AiErrors.InvalidOutput);
        }

        try
        {
            using var document = JsonDocument.Parse(StripFences(raw));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Result.Failure<WorkoutReviewAnalysis>(AiErrors.InvalidOutput);
            }

            var root = document.RootElement;
            var summary = Text(root, "summary", MaxSummary) ?? string.Empty;
            var strengths = List(root, "strengths");
            var improvements = List(root, "improvements");
            var insights = List(root, "insights");
            var recommendations = Recommendations(root);
            if (summary.Length == 0 && strengths.Count == 0 && improvements.Count == 0 && insights.Count == 0 && recommendations.Count == 0)
            {
                return Result.Failure<WorkoutReviewAnalysis>(AiErrors.InvalidOutput);
            }

            return Result.Success(new WorkoutReviewAnalysis(summary, strengths, improvements, insights, recommendations));
        }
        catch (JsonException)
        {
            return Result.Failure<WorkoutReviewAnalysis>(AiErrors.InvalidOutput);
        }
    }

    public static string Serialize(WorkoutReviewAnalysis analysis) => JsonSerializer.Serialize(analysis, StoreOptions);

    public static WorkoutReviewAnalysis? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<WorkoutReviewAnalysis>(json, StoreOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string? NormalizeCategory(string? value)
    {
        var key = new string((value ?? string.Empty).Where(char.IsLetter).ToArray());
        return Categories.FirstOrDefault(category => string.Equals(category, key, StringComparison.OrdinalIgnoreCase));
    }

    private static string StripFences(string raw)
    {
        var text = raw.Trim();
        if (!text.StartsWith("```", StringComparison.Ordinal))
        {
            return text;
        }

        var firstBreak = text.IndexOf('\n');
        var end = text.LastIndexOf("```", StringComparison.Ordinal);
        return firstBreak > 0 && end > firstBreak ? text[(firstBreak + 1)..end].Trim() : text;
    }

    private static string? Text(JsonElement parent, string name, int max)
    {
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return Clean(element.GetString(), max);
    }

    private static string? Clean(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text) || !AiSafetyPolicy.Allows(text))
        {
            return null;
        }

        return text.Length <= max ? text : text[..max].TrimEnd();
    }

    private static List<string> List(JsonElement parent, string name)
    {
        var items = new List<string>();
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return items;
        }

        foreach (var entry in element.EnumerateArray())
        {
            var text = entry.ValueKind == JsonValueKind.String ? Clean(entry.GetString(), MaxItem) : null;
            if (text is not null && !items.Contains(text, StringComparer.OrdinalIgnoreCase))
            {
                items.Add(text);
            }

            if (items.Count == MaxList)
            {
                break;
            }
        }

        return items;
    }

    private static List<WorkoutReviewRecommendation> Recommendations(JsonElement parent)
    {
        var items = new List<WorkoutReviewRecommendation>();
        if (!parent.TryGetProperty("recommendations", out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return items;
        }

        foreach (var entry in element.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var category = NormalizeCategory(Text(entry, "category", 40));
            var title = Text(entry, "title", MaxTitle);
            var description = Text(entry, "description", MaxDescription);
            if (category is null || title is null || description is null)
            {
                continue;
            }

            items.Add(new WorkoutReviewRecommendation(category, title, description));
            if (items.Count == MaxRecommendations)
            {
                break;
            }
        }

        return items;
    }
}
