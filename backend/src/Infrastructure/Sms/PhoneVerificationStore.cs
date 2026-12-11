using LifeFitAI.Application.Sms;
using LifeFitAI.Domain.Sms;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Sms;

public sealed class PhoneVerificationStore : IPhoneVerificationStore
{
    private readonly ApplicationDbContext _db;

    public PhoneVerificationStore(ApplicationDbContext db) => _db = db;

    public Task AddAsync(PhoneVerificationChallenge challenge, CancellationToken cancellationToken)
    {
        _db.PhoneVerificationChallenges.Add(challenge);
        return Task.CompletedTask;
    }

    public async Task InvalidateActiveAsync(Guid userId, string purpose, DateTime utcNow, CancellationToken cancellationToken)
    {
        var active = await _db.PhoneVerificationChallenges
            .Where(challenge => challenge.UserId == userId && challenge.Purpose == purpose && challenge.ConsumedAt == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var challenge in active)
        {
            challenge.SoftDelete(utcNow);
        }
    }

    public Task<PhoneVerificationChallenge?> FindActiveAsync(Guid userId, string purpose, CancellationToken cancellationToken) =>
        _db.PhoneVerificationChallenges
            .Where(challenge => challenge.UserId == userId && challenge.Purpose == purpose && challenge.ConsumedAt == null)
            .OrderByDescending(challenge => challenge.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CountCreatedSinceAsync(Guid userId, DateTime sinceUtc, CancellationToken cancellationToken) =>
        _db.PhoneVerificationChallenges.CountAsync(
            challenge => challenge.UserId == userId && challenge.CreatedAt >= sinceUtc,
            cancellationToken);
}
