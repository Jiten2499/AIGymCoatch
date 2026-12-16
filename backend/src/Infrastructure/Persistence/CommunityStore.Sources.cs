using LifeFitAI.Application.Community;
using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed partial class CommunityStore
{
    public async Task<CommunityProfile?> ProfileAsync(Guid tenantId, Guid viewerId, Guid memberId, CancellationToken cancellationToken)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(item => item.Id == memberId, cancellationToken).ConfigureAwait(false);
        var membership = await _db.TenantMembers.AsNoTracking().FirstOrDefaultAsync(item => item.TenantId == tenantId && item.UserId == memberId && item.Status == MembershipStatus.Active, cancellationToken).ConfigureAwait(false);
        if (user is null || (membership is null && memberId != viewerId))
        {
            return null;
        }

        if (memberId != viewerId && (await IsBlockedAsync(tenantId, viewerId, memberId, cancellationToken).ConfigureAwait(false) || !await CanSeeMemberAsync(viewerId, memberId, cancellationToken).ConfigureAwait(false)))
        {
            return null;
        }

        var gym = await _db.Tenants.AsNoTracking().Where(item => item.Id == tenantId).Select(item => item.Name).FirstAsync(cancellationToken).ConfigureAwait(false);
        var posts = await _db.CommunityPosts.CountAsync(item => item.TenantId == tenantId && item.AuthorUserId == memberId && item.Status == CommunityPostStatus.Published, cancellationToken).ConfigureAwait(false);
        var followers = await _db.CommunityFollows.CountAsync(item => item.TenantId == tenantId && item.FollowingUserId == memberId, cancellationToken).ConfigureAwait(false);
        var following = await _db.CommunityFollows.CountAsync(item => item.TenantId == tenantId && item.FollowerUserId == memberId, cancellationToken).ConfigureAwait(false);
        var isFollowing = memberId != viewerId && await FollowsAsync(tenantId, viewerId, memberId, cancellationToken).ConfigureAwait(false);
        return new CommunityProfile(memberId, DisplayName(user.FirstName, user.LastName), gym, membership?.JoinedAt, posts, followers, following, memberId == viewerId, isFollowing, false, !string.IsNullOrWhiteSpace(user.PhotoStorageKey));
    }

    public async Task<IReadOnlyList<CommunityMemberItem>> MembersAsync(Guid tenantId, Guid viewerId, string? term, CancellationToken cancellationToken)
    {
        var visible = UserVisibilityQuery.Visible(_db, viewerId).Select(user => user.Id);
        var query = from membership in _db.TenantMembers.AsNoTracking()
                    join user in _db.Users.AsNoTracking() on membership.UserId equals user.Id
                    where membership.TenantId == tenantId && membership.Status == MembershipStatus.Active && membership.UserId != viewerId && visible.Contains(user.Id)
                        && !_db.CommunityBlocks.Any(block => block.TenantId == tenantId && block.Kind == CommunityBlockKind.Block && ((block.ActorUserId == viewerId && block.TargetUserId == user.Id) || (block.ActorUserId == user.Id && block.TargetUserId == viewerId)))
                    select new { user.Id, user.FirstName, user.LastName, user.PhotoStorageKey };
        if (!string.IsNullOrWhiteSpace(term))
        {
            var text = term.Trim();
            query = query.Where(item => (item.FirstName + " " + item.LastName).Contains(text));
        }

        var rows = await query.OrderBy(item => item.FirstName).Take(20).ToListAsync(cancellationToken).ConfigureAwait(false);
        var followed = await _db.CommunityFollows.AsNoTracking().Where(item => item.TenantId == tenantId && item.FollowerUserId == viewerId).Select(item => item.FollowingUserId).ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.Select(item => new CommunityMemberItem(item.Id, DisplayName(item.FirstName, item.LastName), !string.IsNullOrWhiteSpace(item.PhotoStorageKey), followed.Contains(item.Id))).ToArray();
    }

    public async Task<CommunityFollowingPage> FollowingAsync(Guid tenantId, Guid viewerId, int take, CancellationToken cancellationToken)
    {
        var ids = await _db.CommunityFollows.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.FollowerUserId == viewerId)
            .Select(item => item.FollowingUserId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (ids.Count == 0)
        {
            return new CommunityFollowingPage([], 0);
        }

        var members = UserVisibilityQuery.Visible(_db, viewerId)
            .Where(user => ids.Contains(user.Id)
                && _db.TenantMembers.Any(membership => membership.TenantId == tenantId && membership.UserId == user.Id && membership.Status == MembershipStatus.Active)
                && !_db.CommunityBlocks.Any(block => block.TenantId == tenantId && block.Kind == CommunityBlockKind.Block && ((block.ActorUserId == viewerId && block.TargetUserId == user.Id) || (block.ActorUserId == user.Id && block.TargetUserId == viewerId))));
        var total = await members.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await members.OrderBy(user => user.FirstName).ThenBy(user => user.LastName).Take(Math.Clamp(take, 1, 50))
            .Select(user => new { user.Id, user.FirstName, user.LastName, user.PhotoStorageKey })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var items = rows.Select(item => new CommunityMemberItem(item.Id, DisplayName(item.FirstName, item.LastName), !string.IsNullOrWhiteSpace(item.PhotoStorageKey), true)).ToArray();
        return new CommunityFollowingPage(items, total);
    }

    public Task<bool> IsActiveMemberAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        _db.TenantMembers.AnyAsync(item => item.TenantId == tenantId && item.UserId == userId && item.Status == MembershipStatus.Active, cancellationToken);

    public Task<bool> CanSeeMemberAsync(Guid viewerId, Guid memberId, CancellationToken cancellationToken) =>
        UserVisibilityQuery.Visible(_db, viewerId).AnyAsync(user => user.Id == memberId, cancellationToken);

    public async Task<WorkoutShareFacts?> WorkoutFactsAsync(Guid tenantId, Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await _db.WorkoutSessions.AsNoTracking().FirstOrDefaultAsync(item => item.TenantId == tenantId && item.Id == sessionId, cancellationToken).ConfigureAwait(false);
        if (session is null)
        {
            return null;
        }

        var completed = session.Status == SessionStatus.Completed && session.CompletedAt is not null;
        var name = "Workout";
        if (session.WorkoutProgramDayId is Guid dayId)
        {
            name = await _db.WorkoutProgramDays.AsNoTracking().Where(item => item.Id == dayId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? name;
        }
        else if (session.WorkoutProgramId is Guid programId)
        {
            name = await _db.WorkoutPrograms.AsNoTracking().Where(item => item.Id == programId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? name;
        }

        var exerciseCount = await _db.WorkoutSessionExercises.CountAsync(item => item.WorkoutSessionId == session.Id, cancellationToken).ConfigureAwait(false);
        var setCount = await (
            from set in _db.WorkoutSets.AsNoTracking()
            join item in _db.WorkoutSessionExercises.AsNoTracking() on set.WorkoutSessionExerciseId equals item.Id
            where item.WorkoutSessionId == session.Id && set.Completed
            select set).CountAsync(cancellationToken).ConfigureAwait(false);
        var muscles = await (
            from item in _db.WorkoutSessionExercises.AsNoTracking()
            join exercise in _db.Exercises.AsNoTracking() on item.ExerciseId equals exercise.Id
            where item.WorkoutSessionId == session.Id
            select exercise.MuscleGroup).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        var muscleText = string.Join(" · ", muscles.Select(item => item.ToString()));
        if (muscleText.Length > 200)
        {
            muscleText = muscleText[..200];
        }

        return new WorkoutShareFacts(session.Id, session.UserId, completed, name, session.DurationSeconds ?? 0, exerciseCount, setCount, muscleText, session.CompletedAt ?? session.StartedAt ?? DateTime.UnixEpoch);
    }

    public async Task<RecordShareFacts?> RecordFactsAsync(Guid tenantId, Guid userId, Guid exerciseId, CancellationToken cancellationToken)
    {
        var rows = await (
            from set in _db.WorkoutSets.AsNoTracking()
            join item in _db.WorkoutSessionExercises.AsNoTracking() on set.WorkoutSessionExerciseId equals item.Id
            join session in _db.WorkoutSessions.AsNoTracking() on item.WorkoutSessionId equals session.Id
            join exercise in _db.Exercises.AsNoTracking() on item.ExerciseId equals exercise.Id
            where session.TenantId == tenantId && session.UserId == userId && session.Status == SessionStatus.Completed && set.Completed && item.ExerciseId == exerciseId
            select new { exercise.Name, set.Weight, set.Reps, session.CompletedAt }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var best = rows
            .Select(row => new { row, Score = PersonalRecords.EpleyOneRepMax(row.Weight, row.Reps) ?? 0 })
            .OrderByDescending(row => row.Score)
            .ThenByDescending(row => row.row.CompletedAt)
            .FirstOrDefault();
        if (best is null || best.Score <= 0 || best.row.CompletedAt is null)
        {
            return null;
        }

        return new RecordShareFacts(exerciseId, best.row.Name, best.row.Weight, best.row.Reps, best.row.CompletedAt.Value);
    }

    public async Task<IReadOnlyList<CommunityShareAchievement>> AchievementsAsync(Guid tenantId, Guid userId, DateTime utcNow, CancellationToken cancellationToken)
    {
        var dates = await _db.WorkoutSessions.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.UserId == userId && item.Status == SessionStatus.Completed && item.CompletedAt != null)
            .OrderBy(item => item.CompletedAt)
            .Select(item => item.CompletedAt!.Value)
            .Take(250)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var total = dates.Count == 250
            ? await _db.WorkoutSessions.CountAsync(item => item.TenantId == tenantId && item.UserId == userId && item.Status == SessionStatus.Completed, cancellationToken).ConfigureAwait(false)
            : dates.Count;
        var results = new List<CommunityShareAchievement>();
        var streak = Streak(dates, DateOnly.FromDateTime(utcNow));
        if (streak >= 3)
        {
            results.Add(new CommunityShareAchievement("streak", $"{streak}-Day Workout Streak", $"Completed workouts consistently for {streak} days.", utcNow));
        }

        foreach (var milestone in new[] { 10, 25, 50, 100, 250 })
        {
            if (total < milestone || dates.Count < milestone)
            {
                continue;
            }

            results.Add(new CommunityShareAchievement($"workouts:{milestone}", $"{milestone} Workouts Completed", $"Reached a {milestone}-session milestone.", dates[milestone - 1]));
        }

        return results;
    }

    public async Task<CommunityShareOptions> ShareOptionsAsync(Guid tenantId, Guid userId, DateTime utcNow, CancellationToken cancellationToken)
    {
        var sessionIds = await _db.WorkoutSessions.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.UserId == userId && item.Status == SessionStatus.Completed)
            .OrderByDescending(item => item.CompletedAt)
            .Take(10)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var sessions = new List<CommunityShareSession>();
        foreach (var sessionId in sessionIds)
        {
            var facts = await WorkoutFactsAsync(tenantId, sessionId, cancellationToken).ConfigureAwait(false);
            if (facts is { Completed: true })
            {
                sessions.Add(new CommunityShareSession(facts.SessionId, facts.Name, facts.CompletedAt, facts.DurationSeconds, facts.ExerciseCount, facts.SetCount, facts.Muscles));
            }
        }

        var exerciseIds = await (
            from set in _db.WorkoutSets.AsNoTracking()
            join item in _db.WorkoutSessionExercises.AsNoTracking() on set.WorkoutSessionExerciseId equals item.Id
            join session in _db.WorkoutSessions.AsNoTracking() on item.WorkoutSessionId equals session.Id
            where session.TenantId == tenantId && session.UserId == userId && session.Status == SessionStatus.Completed && set.Completed && set.Weight > 0
            select item.ExerciseId).Distinct().Take(20).ToListAsync(cancellationToken).ConfigureAwait(false);
        var records = new List<CommunityShareRecord>();
        foreach (var exerciseId in exerciseIds)
        {
            var record = await RecordFactsAsync(tenantId, userId, exerciseId, cancellationToken).ConfigureAwait(false);
            if (record is not null)
            {
                records.Add(new CommunityShareRecord(record.ExerciseId, record.ExerciseName, record.Weight, record.Reps, record.AchievedAt));
            }
        }

        var achievements = await AchievementsAsync(tenantId, userId, utcNow, cancellationToken).ConfigureAwait(false);
        return new CommunityShareOptions(sessions, records, achievements);
    }

    public Task AddMediaAsync(CommunityPostMedia media, CancellationToken cancellationToken) =>
        _db.CommunityPostMedia.AddAsync(media, cancellationToken).AsTask();

    public Task<CommunityPostMedia?> ActiveMediaAsync(Guid tenantId, Guid postId, CancellationToken cancellationToken) =>
        _db.CommunityPostMedia.FirstOrDefaultAsync(item => item.TenantId == tenantId && item.PostId == postId, cancellationToken);

    public Task<CommunityPostMedia?> FindMediaAsync(Guid tenantId, Guid mediaId, CancellationToken cancellationToken) =>
        _db.CommunityPostMedia.FirstOrDefaultAsync(item => item.TenantId == tenantId && item.Id == mediaId, cancellationToken);

    private static int Streak(IReadOnlyList<DateTime> completed, DateOnly today)
    {
        var dates = completed.Select(DateOnly.FromDateTime).ToHashSet();
        var cursor = dates.Contains(today) ? today : today.AddDays(-1);
        var count = 0;
        while (dates.Contains(cursor))
        {
            count++;
            cursor = cursor.AddDays(-1);
        }

        return count;
    }
}
