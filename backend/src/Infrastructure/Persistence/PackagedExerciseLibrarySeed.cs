using LifeFitAI.Application.Fitness.ExerciseLibrary;

namespace LifeFitAI.Infrastructure.Persistence;

/// <summary>Reads the seed JSON that the API project copies next to its binaries under SeedData.</summary>
public sealed class PackagedExerciseLibrarySeed : IExerciseLibrarySeedSource
{
    public const string FileName = "growfit_common_exercise_seed_library.json";

    public Stream? OpenPackagedSeed()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "SeedData", FileName);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }
}
