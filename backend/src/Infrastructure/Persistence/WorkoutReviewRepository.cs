using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Domain.Fitness;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class WorkoutReviewRepository : IWorkoutReviewRepository
{
    private readonly ApplicationDbContext _db;

    public WorkoutReviewRepository(ApplicationDbContext db) => _db = db;

    public Task<WorkoutReview?> GetBySessionAsync(Guid tenantId, Guid userId, Guid sessionId, CancellationToken cancellationToken) =>
        _db.WorkoutReviews.FirstOrDefaultAsync(item => item.TenantId == tenantId && item.UserId == userId && item.WorkoutSessionId == sessionId, cancellationToken);

    public Task<WorkoutReview?> GetSnapshotBySessionAsync(Guid tenantId, Guid userId, Guid sessionId, CancellationToken cancellationToken) =>
        _db.WorkoutReviews.AsNoTracking().FirstOrDefaultAsync(item => item.TenantId == tenantId && item.UserId == userId && item.WorkoutSessionId == sessionId, cancellationToken);

    public Task AddAsync(WorkoutReview review, CancellationToken cancellationToken) =>
        _db.WorkoutReviews.AddAsync(review, cancellationToken).AsTask();
}
