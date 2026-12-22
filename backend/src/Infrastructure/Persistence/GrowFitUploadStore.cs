using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class GrowFitUploadStore : IGrowFitUploadStore
{
    private readonly ApplicationDbContext _db;

    public GrowFitUploadStore(ApplicationDbContext db) => _db = db;

    public Task<GrowFitUploadSession?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Set<GrowFitUploadSession>().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task AddAsync(GrowFitUploadSession session, CancellationToken cancellationToken) =>
        await _db.Set<GrowFitUploadSession>().AddAsync(session, cancellationToken).ConfigureAwait(false);
}
