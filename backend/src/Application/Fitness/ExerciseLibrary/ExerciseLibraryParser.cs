using System.Text.Json;
using System.Text.Json.Serialization;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Fitness.ExerciseLibrary;

public static class ExerciseLibraryParser
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public static async Task<Result<ExerciseSeedFile>> ParseAsync(Stream content, CancellationToken cancellationToken)
    {
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(content, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return Result.Failure<ExerciseSeedFile>(ExerciseLibraryErrors.InvalidFile);
        }

        using (document)
        {
            var root = document.RootElement;
            JsonElement list;
            if (root.ValueKind == JsonValueKind.Array)
            {
                list = root;
            }
            else if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("exercises", out var property) && property.ValueKind == JsonValueKind.Array)
            {
                list = property;
            }
            else
            {
                return Result.Failure<ExerciseSeedFile>(ExerciseLibraryErrors.InvalidFile);
            }

            if (list.GetArrayLength() > ExerciseCatalogLimits.MaxRecords)
            {
                return Result.Failure<ExerciseSeedFile>(ExerciseLibraryErrors.TooManyRecords);
            }

            var entries = new List<ExerciseSeedEntry>(list.GetArrayLength());
            var position = 0;
            foreach (var element in list.EnumerateArray())
            {
                position++;
                entries.Add(Map(element, position));
            }

            return Result.Success(new ExerciseSeedFile(entries));
        }
    }

    private static ExerciseSeedEntry Map(JsonElement element, int position)
    {
        SeedDto? dto;
        try
        {
            dto = element.Deserialize<SeedDto>(Options);
        }
        catch (JsonException)
        {
            return new ExerciseSeedEntry($"Record {position}", null, "The record is not a valid exercise object.");
        }

        if (dto is null)
        {
            return new ExerciseSeedEntry($"Record {position}", null, "The record is empty.");
        }

        var name = dto.Name?.Trim() ?? string.Empty;
        var display = name.Length > 0 ? name : $"Record {position}";
        var reason = Validate(dto, name, out var item);
        return new ExerciseSeedEntry(display, reason is null ? item : null, reason);
    }

    private static string? Validate(SeedDto dto, string name, out ExerciseSeedItem? item)
    {
        item = null;
        if (name.Length == 0 || name.Length > ExerciseCatalogLimits.MaxNameLength)
        {
            return "Name is required and must be 200 characters or fewer.";
        }

        if (!ExerciseCatalogMapping.TryMuscleGroup(dto.MuscleGroup, out var group))
        {
            return $"Unsupported muscle group '{dto.MuscleGroup}'.";
        }

        if (!ExerciseCatalogMapping.TryExerciseType(dto.Type, out var type))
        {
            return $"Unsupported exercise type '{dto.Type}'.";
        }

        if (!ExerciseCatalogMapping.TryDifficulty(dto.Difficulty, out var difficulty))
        {
            return $"Unsupported difficulty '{dto.Difficulty}'.";
        }

        var equipmentItems = Clean(dto.Equipment);
        var equipment = equipmentItems.Count == 0 ? ExerciseCatalogLimits.NoEquipment : string.Join(", ", equipmentItems);
        var instructions = string.Join('\n', Clean(dto.Instructions));
        var description = dto.Description?.Trim();
        if (equipment.Length > ExerciseCatalogLimits.MaxEquipmentLength)
        {
            return "Equipment is longer than 100 characters.";
        }

        if (instructions.Length > ExerciseCatalogLimits.MaxInstructionsLength)
        {
            return "Instructions are longer than 2000 characters.";
        }

        if ((description?.Length ?? 0) > ExerciseCatalogLimits.MaxDescriptionLength)
        {
            return "Description is longer than 1000 characters.";
        }

        var aliases = Clean(dto.Aliases);
        if (aliases.Any(alias => alias.Length > ExerciseCatalogLimits.MaxNameLength))
        {
            return "An alias is longer than 200 characters.";
        }

        var muscles = Muscles(dto.Muscles, out var muscleError);
        if (muscleError is not null)
        {
            return muscleError;
        }

        var prescription = Prescription(dto.DefaultPrescription, out var prescriptionError);
        if (prescriptionError is not null)
        {
            return prescriptionError;
        }

        var slug = Slug(dto.Slug, name);
        if (slug.Length == 0 || slug.Length > ExerciseCatalogLimits.MaxNameLength)
        {
            return "A valid slug could not be built.";
        }

        item = new ExerciseSeedItem(name, slug, group, type, difficulty, equipment, description, instructions.Length == 0 ? null : instructions, aliases, muscles, prescription);
        return null;
    }

    private static string Slug(string? provided, string name)
    {
        var slug = ExerciseNameNormalizer.Slugify(provided);
        return slug.Length > 0 ? slug : ExerciseNameNormalizer.Slugify(name);
    }

    private static List<string> Clean(IEnumerable<string?>? values) =>
        values is null
            ? []
            : values.Select(value => value?.Trim() ?? string.Empty).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static List<SeedMuscle> Muscles(MusclesDto? dto, out string? error)
    {
        error = null;
        var result = new List<SeedMuscle>();
        if (dto is null)
        {
            return result;
        }

        foreach (var (role, names) in new[] { (ExerciseMuscleRole.Primary, dto.Primary), (ExerciseMuscleRole.Secondary, dto.Secondary), (ExerciseMuscleRole.Supporting, dto.Supporting) })
        {
            foreach (var name in Clean(names))
            {
                if (name.Length > ExerciseCatalogLimits.MaxMuscleNameLength)
                {
                    error = "A muscle name is longer than 100 characters.";
                    return result;
                }

                result.Add(new SeedMuscle(role, name));
            }
        }

        return result;
    }

    private static SeedPrescription? Prescription(PrescriptionDto? dto, out string? error)
    {
        error = null;
        if (dto is null)
        {
            return null;
        }

        var reps = dto.Reps is { ValueKind: JsonValueKind.String or JsonValueKind.Number } element ? element.ToString().Trim() : null;
        if (reps is { Length: > ExerciseCatalogLimits.MaxRepsLength })
        {
            error = "Default reps are longer than 50 characters.";
            return null;
        }

        if (dto.Sets is < 1 or > 20 || dto.DurationSeconds is < 1 or > 7200 || dto.RestSeconds is < 0 or > 3600)
        {
            error = "The default prescription has a value outside the supported range.";
            return null;
        }

        var unit = dto.DurationUnit?.Trim();
        if (unit is { Length: > 50 })
        {
            error = "The default duration unit is longer than 50 characters.";
            return null;
        }

        return new SeedPrescription(dto.Sets, string.IsNullOrWhiteSpace(reps) ? null : reps, dto.DurationSeconds, string.IsNullOrWhiteSpace(unit) ? null : unit, dto.RestSeconds);
    }

    private sealed class SeedDto
    {
        public string? Name { get; set; }

        public string? Slug { get; set; }

        public string? MuscleGroup { get; set; }

        public string? Type { get; set; }

        public string? Difficulty { get; set; }

        public List<string?>? Equipment { get; set; }

        public string? Description { get; set; }

        public List<string?>? Instructions { get; set; }

        public List<string?>? Aliases { get; set; }

        public MusclesDto? Muscles { get; set; }

        public PrescriptionDto? DefaultPrescription { get; set; }
    }

    private sealed class MusclesDto
    {
        public List<string?>? Primary { get; set; }

        public List<string?>? Secondary { get; set; }

        public List<string?>? Supporting { get; set; }
    }

    private sealed class PrescriptionDto
    {
        public int? Sets { get; set; }

        public JsonElement? Reps { get; set; }

        public int? DurationSeconds { get; set; }

        public string? DurationUnit { get; set; }

        public int? RestSeconds { get; set; }
    }
}
