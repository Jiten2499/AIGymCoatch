using System.Text.Json;
using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Fitness.ExerciseLibrary;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Application.Tests.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Fitness;

/// <summary>
/// Opt-in LocalDB verification of the exercise library import against the real schema.
/// Set LIFEFIT_SQL_CONNECTION to a database that has Liquibase changeset 074 applied.
/// Set LIFEFIT_EXERCISE_IMPORT to "dry" for a read-only run or "apply" to also write.
/// Set LIFEFIT_EXERCISE_IMPORT_REPORTS to a folder to keep the JSON reports.
/// </summary>
public sealed class ExerciseLibrarySqlTests
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    [ExerciseImportSqlFact]
    public async Task Import_AgainstRealDatabase_IsDryRunnableTransactionalAndIdempotent()
    {
        var mode = Environment.GetEnvironmentVariable("LIFEFIT_EXERCISE_IMPORT")!.Trim().ToLowerInvariant();
        var before = await FingerprintAsync();

        var dry = await RunAsync(dryRun: true);
        Keep("dry-run", dry);
        (await FingerprintAsync()).Should().Equal(before, "a dry run must not write anything");
        dry.InvalidCount.Should().Be(0);
        dry.FailedCount.Should().Be(0);
        (dry.InsertedCount + dry.SkippedCount + dry.AmbiguousCount).Should().Be(dry.Total);

        if (mode != "apply")
        {
            return;
        }

        var first = await RunAsync(dryRun: false);
        Keep("import", first);
        first.FailedCount.Should().Be(0);
        first.InsertedCount.Should().Be(dry.InsertedCount);
        first.Inserted.Should().OnlyContain(item => item.Id != null);

        var second = await RunAsync(dryRun: false);
        Keep("import-second-run", second);
        second.InsertedCount.Should().Be(0);
        second.FailedCount.Should().Be(0);

        var after = await FingerprintAsync();
        foreach (var (key, value) in before)
        {
            after.Should().ContainKey(key);
            after[key].Should().Be(value, $"existing record {key} must be unchanged");
        }

        after.Count.Should().Be(before.Count + first.InsertedCount);
    }

    private static async Task<ExerciseLibraryImportReport> RunAsync(bool dryRun)
    {
        await using var db = CreateContext();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(userId);
        actor.TenantId.Returns(tenantId);
        var roles = Substitute.For<IRoleRepository>();
        roles.GetRoleNamesAsync(userId, tenantId, Arg.Any<CancellationToken>()).Returns(new[] { RoleNames.SuperAdmin });
        var permissions = Substitute.For<IPermissionService>();
        permissions.HasPermissionAsync(userId, tenantId, PermissionCodes.PlatformAdmin, Arg.Any<CancellationToken>()).Returns(true);
        var handler = new ImportExerciseLibraryCommandHandler(
            actor,
            roles,
            permissions,
            new ExerciseLibraryRepository(db),
            new PackagedExerciseLibrarySeed(),
            new UnitOfWork(db, Substitute.For<IPermissionCacheInvalidator>()),
            NullLogger<ImportExerciseLibraryCommandHandler>.Instance);

        var seed = Path.Combine(AppContext.BaseDirectory, "SeedData", PackagedExerciseLibrarySeed.FileName);
        await using var stream = File.Exists(seed) ? File.OpenRead(seed) : File.OpenRead(RepositorySeed());
        var result = await handler.Handle(new ImportExerciseLibraryCommand(stream, dryRun), CancellationToken.None);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    /// <summary>Every existing exercise and media row as a single comparable string, including RowVersion.</summary>
    private static async Task<Dictionary<string, string>> FingerprintAsync()
    {
        await using var db = CreateContext();
        var exercises = await db.Exercises.AsNoTracking().IgnoreQueryFilters().ToListAsync();
        var media = await db.ExerciseMedia.AsNoTracking().IgnoreQueryFilters().ToListAsync();
        var result = new Dictionary<string, string>();
        foreach (var item in exercises)
        {
            result[$"exercise:{item.Id}"] = string.Join('|', item.TenantId, item.Name, item.Slug, item.Description, item.Instructions, item.MuscleGroup, item.Equipment, item.ExerciseType, item.Difficulty, item.IsActive, item.DeletedAt, item.UpdatedAt.Ticks, Convert.ToHexString(item.RowVersion));
        }

        foreach (var item in media)
        {
            result[$"media:{item.Id}"] = string.Join('|', item.ExerciseId, item.MediaType, item.ProviderFileId, item.Status, item.IsPrimary, item.UpdatedAt.Ticks, Convert.ToHexString(item.RowVersion));
        }

        return result;
    }

    private static void Keep(string name, ExerciseLibraryImportReport report)
    {
        var folder = Environment.GetEnvironmentVariable("LIFEFIT_EXERCISE_IMPORT_REPORTS");
        if (!string.IsNullOrWhiteSpace(folder))
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, $"{name}.json"), JsonSerializer.Serialize(report, Json));
        }
    }

    private static string RepositorySeed()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "database", "seed", PackagedExerciseLibrarySeed.FileName)))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "database", "seed", PackagedExerciseLibrarySeed.FileName);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(Environment.GetEnvironmentVariable("LIFEFIT_SQL_CONNECTION"))
            .AddInterceptors(new AuditableEntityInterceptor(new UtcClock(), new EmptyActor()))
            .Options;
        return new ApplicationDbContext(options);
    }
}

internal sealed class ExerciseImportSqlFactAttribute : FactAttribute
{
    public ExerciseImportSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LIFEFIT_SQL_CONNECTION"))
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LIFEFIT_EXERCISE_IMPORT")))
        {
            Skip = "Set LIFEFIT_SQL_CONNECTION and LIFEFIT_EXERCISE_IMPORT (dry or apply) to run the LocalDB exercise import check.";
        }
    }
}
