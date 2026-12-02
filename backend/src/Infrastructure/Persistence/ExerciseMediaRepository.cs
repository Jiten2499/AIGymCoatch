using LifeFitAI.Application.Fitness.ExerciseMedia;
using LifeFitAI.Domain.Fitness;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class ExerciseMediaRepository : IExerciseMediaRepository
{
    private readonly ApplicationDbContext _db;

    public ExerciseMediaRepository(ApplicationDbContext db) => _db = db;

    public Task AddAsync(Domain.Fitness.ExerciseMedia media, CancellationToken cancellationToken) =>
        _db.ExerciseMedia.AddAsync(media, cancellationToken).AsTask();

    public Task<Domain.Fitness.ExerciseMedia?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        _db.ExerciseMedia.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Domain.Fitness.ExerciseMedia>> ListForExerciseAsync(Guid exerciseId, CancellationToken cancellationToken) =>
        await _db.ExerciseMedia.AsNoTracking()
            .Where(item => item.ExerciseId == exerciseId)
            .OrderBy(item => item.DisplayOrder)
            .ThenByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Domain.Fitness.ExerciseMedia>> ListPublishedForExercisesAsync(
        IReadOnlyCollection<Guid> exerciseIds,
        CancellationToken cancellationToken)
    {
        if (exerciseIds.Count == 0)
        {
            return Array.Empty<Domain.Fitness.ExerciseMedia>();
        }

        return await _db.ExerciseMedia.AsNoTracking()
            .Where(item => exerciseIds.Contains(item.ExerciseId) && item.Status == ExerciseMediaStatus.Published)
            .OrderBy(item => item.ExerciseId)
            .ThenBy(item => item.DisplayOrder)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Domain.Fitness.ExerciseMedia>> ListPrimaryCandidatesAsync(
        Guid exerciseId,
        ExerciseMediaType mediaType,
        CancellationToken cancellationToken) =>
        await _db.ExerciseMedia
            .Where(item =>
                item.ExerciseId == exerciseId
                && item.MediaType == mediaType
                && item.Status == ExerciseMediaStatus.Published
                && item.IsPrimary)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
