using LifeFitAI.Application.Fitness.ExerciseLibrary;
using LifeFitAI.Domain.Fitness;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class ExerciseLibraryRepository : IExerciseLibraryRepository
{
    private readonly ApplicationDbContext _db;

    public ExerciseLibraryRepository(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<CatalogueEntry>> ListCatalogueAsync(CancellationToken cancellationToken)
    {
        var exercises = await _db.Exercises.AsNoTracking()
            .Select(exercise => new { exercise.Id, exercise.Name, exercise.Slug, exercise.TenantId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var aliases = await _db.ExerciseAliases.AsNoTracking()
            .Select(alias => new { alias.ExerciseId, alias.Alias })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var byExercise = aliases.ToLookup(alias => alias.ExerciseId, alias => alias.Alias);
        return exercises
            .Select(exercise => new CatalogueEntry(
                exercise.Id,
                exercise.Name,
                exercise.Slug,
                exercise.TenantId is null ? MatchScopes.System : MatchScopes.Custom,
                byExercise[exercise.Id].ToArray()))
            .ToArray();
    }

    public async Task AddAsync(
        Exercise exercise,
        IReadOnlyList<ExerciseAlias> aliases,
        IReadOnlyList<ExerciseMuscleTarget> targets,
        ExerciseDefaultPrescription? prescription,
        CancellationToken cancellationToken)
    {
        await _db.Exercises.AddAsync(exercise, cancellationToken).ConfigureAwait(false);
        await _db.ExerciseAliases.AddRangeAsync(aliases, cancellationToken).ConfigureAwait(false);
        await _db.ExerciseMuscleTargets.AddRangeAsync(targets, cancellationToken).ConfigureAwait(false);
        if (prescription is not null)
        {
            await _db.ExerciseDefaultPrescriptions.AddAsync(prescription, cancellationToken).ConfigureAwait(false);
        }
    }
}
