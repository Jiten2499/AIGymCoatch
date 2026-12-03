using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Results;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Application.Fitness.ExerciseLibrary;

public sealed class ImportExerciseLibraryCommandHandler : IRequestHandler<ImportExerciseLibraryCommand, Result<ExerciseLibraryImportReport>>
{
    private const string PackagedSource = "Packaged seed";
    private const string UploadSource = "Uploaded file";

    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly IExerciseLibraryRepository _library;
    private readonly IExerciseLibrarySeedSource _seed;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ImportExerciseLibraryCommandHandler> _logger;

    public ImportExerciseLibraryCommandHandler(
        ICurrentActor actor,
        IRoleRepository roles,
        IPermissionService permissions,
        IExerciseLibraryRepository library,
        IExerciseLibrarySeedSource seed,
        IUnitOfWork unitOfWork,
        ILogger<ImportExerciseLibraryCommandHandler> logger)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _library = library;
        _seed = seed;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<ExerciseLibraryImportReport>> Handle(ImportExerciseLibraryCommand request, CancellationToken cancellationToken)
    {
        var gate = await PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken).ConfigureAwait(false);
        if (gate.IsFailure)
        {
            return Result.Failure<ExerciseLibraryImportReport>(gate.Error);
        }

        var packaged = request.Content is null;
        await using var packagedStream = packaged ? _seed.OpenPackagedSeed() : null;
        var content = request.Content ?? packagedStream;
        if (content is null)
        {
            return Result.Failure<ExerciseLibraryImportReport>(ExerciseLibraryErrors.SeedMissing);
        }

        var parsed = await ExerciseLibraryParser.ParseAsync(content, cancellationToken).ConfigureAwait(false);
        if (parsed.IsFailure)
        {
            return Result.Failure<ExerciseLibraryImportReport>(parsed.Error);
        }

        var plan = await PlanAsync(parsed.Value, cancellationToken).ConfigureAwait(false);
        var failed = new List<ImportIssueItem>();
        var inserted = plan.Inserts.Select(insert => new InsertedExerciseItem(request.DryRun ? null : insert.Exercise.Id, insert.Exercise.Name, insert.Item.Slug, insert.Item.MuscleGroup.ToString(), insert.Item.ExerciseType.ToString())).ToList();

        if (!request.DryRun && plan.Inserts.Count > 0)
        {
            try
            {
                await _unitOfWork.ExecuteInTransactionAsync(
                    async token =>
                    {
                        foreach (var insert in plan.Inserts)
                        {
                            await _library.AddAsync(insert.Exercise, insert.Aliases, insert.Targets, insert.Prescription, token).ConfigureAwait(false);
                        }

                        await _unitOfWork.SaveChangesAsync(token).ConfigureAwait(false);
                    },
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Exercise library import failed and was rolled back. Pending inserts: {Count}", plan.Inserts.Count);
                failed.AddRange(plan.Inserts.Select(insert => new ImportIssueItem(insert.Exercise.Name, "The database write failed. The whole import was rolled back and nothing was saved.")));
                inserted.Clear();
            }
        }

        var report = new ExerciseLibraryImportReport(
            request.DryRun,
            packaged ? PackagedSource : UploadSource,
            parsed.Value.Entries.Count,
            inserted,
            plan.Skipped,
            plan.Ambiguous,
            plan.Invalid,
            failed);
        _logger.LogInformation(
            "Exercise library import finished. DryRun {DryRun}, total {Total}, inserted {Inserted}, skipped {Skipped}, ambiguous {Ambiguous}, invalid {Invalid}, failed {Failed}",
            report.DryRun,
            report.Total,
            report.InsertedCount,
            report.SkippedCount,
            report.AmbiguousCount,
            report.InvalidCount,
            report.FailedCount);
        return Result.Success(report);
    }

    private async Task<ImportPlan> PlanAsync(ExerciseSeedFile file, CancellationToken cancellationToken)
    {
        var catalogue = await _library.ListCatalogueAsync(cancellationToken).ConfigureAwait(false);
        var matcher = new ExerciseLibraryMatcher(catalogue);
        var plan = new ImportPlan();
        foreach (var entry in file.Entries)
        {
            if (entry.Item is null)
            {
                plan.Invalid.Add(new ImportIssueItem(entry.DisplayName, entry.InvalidReason ?? "The record is not valid."));
                continue;
            }

            var item = entry.Item;
            var outcome = matcher.Classify(item.Name, item.Slug, item.Aliases);
            switch (outcome.Kind)
            {
                case MatchKind.Skip:
                    plan.Skipped.Add(new SkippedExerciseItem(item.Name, item.Slug, outcome.Matches[0], outcome.Reason));
                    break;
                case MatchKind.Ambiguous:
                    plan.Ambiguous.Add(new AmbiguousExerciseItem(item.Name, item.Slug, outcome.Reason, outcome.Matches));
                    break;
                default:
                    var insert = Build(item);
                    plan.Inserts.Add(insert);
                    matcher.Register(new CatalogueEntry(insert.Exercise.Id, item.Name, item.Slug, MatchScopes.ThisImport, item.Aliases));
                    break;
            }
        }

        return plan;
    }

    private static PlannedInsert Build(ExerciseSeedItem item)
    {
        var exercise = Exercise.CreateSystem(Guid.NewGuid(), item.Name, item.Slug, item.Description, item.Instructions, item.MuscleGroup, item.Equipment, item.ExerciseType, item.Difficulty);
        var nameKey = ExerciseNameNormalizer.Normalize(item.Name);
        var aliases = item.Aliases
            .Select(alias => (Alias: alias, Normalized: ExerciseNameNormalizer.Normalize(alias)))
            .Where(alias => alias.Normalized.Length > 0 && alias.Normalized != nameKey)
            .DistinctBy(alias => alias.Normalized)
            .Select(alias => ExerciseAlias.Create(Guid.NewGuid(), exercise.Id, alias.Alias, alias.Normalized))
            .ToArray();
        var order = 0;
        var targets = item.Muscles
            .DistinctBy(muscle => (muscle.Role, muscle.Name.ToLowerInvariant()))
            .Select(muscle => ExerciseMuscleTarget.Create(Guid.NewGuid(), exercise.Id, muscle.Role, muscle.Name, order++))
            .ToArray();
        var prescription = item.Prescription is null
            ? null
            : ExerciseDefaultPrescription.Create(Guid.NewGuid(), exercise.Id, item.Prescription.Sets, item.Prescription.Reps, item.Prescription.DurationSeconds, item.Prescription.DurationUnit, item.Prescription.RestSeconds);
        return new PlannedInsert(item, exercise, aliases, targets, prescription);
    }

    private sealed record PlannedInsert(
        ExerciseSeedItem Item,
        Exercise Exercise,
        IReadOnlyList<ExerciseAlias> Aliases,
        IReadOnlyList<ExerciseMuscleTarget> Targets,
        ExerciseDefaultPrescription? Prescription);

    private sealed class ImportPlan
    {
        public List<PlannedInsert> Inserts { get; } = [];

        public List<SkippedExerciseItem> Skipped { get; } = [];

        public List<AmbiguousExerciseItem> Ambiguous { get; } = [];

        public List<ImportIssueItem> Invalid { get; } = [];
    }
}
