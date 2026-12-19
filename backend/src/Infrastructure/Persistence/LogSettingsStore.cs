using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class LogSettingsStore : ILogSettingsStore
{
    private readonly ApplicationDbContext _db;

    public LogSettingsStore(ApplicationDbContext db) => _db = db;

    public Task<PlatformLogSetting?> GetAsync(CancellationToken cancellationToken) =>
        _db.Set<PlatformLogSetting>().SingleOrDefaultAsync(item => item.Id == PlatformLogSetting.SingletonId, cancellationToken);

    public async Task AddAsync(PlatformLogSetting setting, CancellationToken cancellationToken) =>
        await _db.Set<PlatformLogSetting>().AddAsync(setting, cancellationToken).ConfigureAwait(false);
}
