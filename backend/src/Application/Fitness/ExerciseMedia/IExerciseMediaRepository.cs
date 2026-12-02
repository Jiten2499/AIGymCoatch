using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.ExerciseMedia;

public interface IExerciseMediaRepository
{
    Task AddAsync(Domain.Fitness.ExerciseMedia media, CancellationToken cancellationToken);

    Task<Domain.Fitness.ExerciseMedia?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Fitness.ExerciseMedia>> ListForExerciseAsync(Guid exerciseId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Fitness.ExerciseMedia>> ListPublishedForExercisesAsync(
        IReadOnlyCollection<Guid> exerciseIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Fitness.ExerciseMedia>> ListPrimaryCandidatesAsync(
        Guid exerciseId,
        ExerciseMediaType mediaType,
        CancellationToken cancellationToken);
}
