using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.ExerciseLibrary;

public static class ExerciseLibraryErrors
{
    public static readonly Error InvalidFile = new("exercise_library.invalid_file", "The exercise library file is not valid JSON with an exercises list.");
    public static readonly Error TooManyRecords = new("exercise_library.too_many_records", "The exercise library file has too many records.");
    public static readonly Error SeedMissing = new("exercise_library.seed_missing", "The packaged exercise library seed is not available on this server.");
}

/// <summary>Import the common exercise library. A null <paramref name="Content"/> uses the packaged seed file.</summary>
public sealed record ImportExerciseLibraryCommand(Stream? Content, bool DryRun) : IRequest<Result<ExerciseLibraryImportReport>>;

public static class MatchScopes
{
    public const string System = "System";
    public const string Custom = "Custom";
    public const string ThisImport = "ThisImport";
}

public sealed record ExerciseMatchRef(Guid? Id, string Name, string Scope);

public sealed record InsertedExerciseItem(Guid? Id, string Name, string Slug, string MuscleGroup, string ExerciseType);

public sealed record SkippedExerciseItem(string Name, string Slug, ExerciseMatchRef Matched, string MatchedBy);

public sealed record AmbiguousExerciseItem(string Name, string Slug, string Reason, IReadOnlyList<ExerciseMatchRef> Candidates);

public sealed record ImportIssueItem(string Name, string Reason);

public sealed record ExerciseLibraryImportReport(
    bool DryRun,
    string Source,
    int Total,
    IReadOnlyList<InsertedExerciseItem> Inserted,
    IReadOnlyList<SkippedExerciseItem> Skipped,
    IReadOnlyList<AmbiguousExerciseItem> Ambiguous,
    IReadOnlyList<ImportIssueItem> Invalid,
    IReadOnlyList<ImportIssueItem> Failed)
{
    public int InsertedCount => Inserted.Count;

    public int SkippedCount => Skipped.Count;

    public int AmbiguousCount => Ambiguous.Count;

    public int InvalidCount => Invalid.Count;

    public int FailedCount => Failed.Count;
}

/// <summary>A live catalogue exercise as the matcher sees it. Aliases are the stored alias text.</summary>
public sealed record CatalogueEntry(Guid Id, string Name, string? Slug, string Scope, IReadOnlyList<string> Aliases);

public interface IExerciseLibraryRepository
{
    /// <summary>Every live exercise, system and custom, with its aliases. Read-only.</summary>
    Task<IReadOnlyList<CatalogueEntry>> ListCatalogueAsync(CancellationToken cancellationToken);

    Task AddAsync(
        Exercise exercise,
        IReadOnlyList<ExerciseAlias> aliases,
        IReadOnlyList<ExerciseMuscleTarget> targets,
        ExerciseDefaultPrescription? prescription,
        CancellationToken cancellationToken);
}

public interface IExerciseLibrarySeedSource
{
    /// <summary>Opens the seed file shipped with the API, or null when it is not deployed.</summary>
    Stream? OpenPackagedSeed();
}
