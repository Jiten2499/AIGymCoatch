using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class GrowFitBuildStore : IGrowFitBuildStore
{
    private readonly ApplicationDbContext _db;

    public GrowFitBuildStore(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<GrowFitBuild>> ListAsync(CancellationToken cancellationToken) =>
        await _db.Set<GrowFitBuild>().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<GrowFitBuild?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Set<GrowFitBuild>().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<GrowFitBuild?> GetPublishedAsync(string platform, CancellationToken cancellationToken) =>
        _db.Set<GrowFitBuild>().SingleOrDefaultAsync(item => item.Platform == platform && item.IsPublished, cancellationToken);

    public async Task AddAsync(GrowFitBuild build, CancellationToken cancellationToken) =>
        await _db.Set<GrowFitBuild>().AddAsync(build, cancellationToken).ConfigureAwait(false);

    public Task<GrowFitReleaseSetting?> GetSettingsAsync(CancellationToken cancellationToken) =>
        _db.Set<GrowFitReleaseSetting>().SingleOrDefaultAsync(item => item.Id == GrowFitReleaseSetting.SingletonId, cancellationToken);

    public async Task AddSettingsAsync(GrowFitReleaseSetting setting, CancellationToken cancellationToken) =>
        await _db.Set<GrowFitReleaseSetting>().AddAsync(setting, cancellationToken).ConfigureAwait(false);
}
