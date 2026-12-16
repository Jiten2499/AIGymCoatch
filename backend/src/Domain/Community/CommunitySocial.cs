using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Community;

public sealed class CommunityPostMedia : BaseEntity
{
    private CommunityPostMedia()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid PostId { get; private set; }

    public Guid? StoredFileId { get; private set; }

    public string? LocalStorageKey { get; private set; }

    public string ContentType { get; private set; } = string.Empty;

    public long FileSize { get; private set; }

    public int DisplayOrder { get; private set; }

    public static CommunityPostMedia Create(Guid id, Guid tenantId, Guid postId, Guid storedFileId, string contentType, long fileSize) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            PostId = postId,
            StoredFileId = storedFileId,
            ContentType = contentType,
            FileSize = fileSize,
        };

    public static CommunityPostMedia CreateLocal(Guid id, Guid tenantId, Guid postId, string storageKey, string contentType, long fileSize) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            PostId = postId,
            LocalStorageKey = storageKey,
            ContentType = contentType,
            FileSize = fileSize,
        };
}

public sealed class CommunityPostLike : BaseEntity
{
    private CommunityPostLike()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid PostId { get; private set; }

    public Guid UserId { get; private set; }

    public static CommunityPostLike Create(Guid id, Guid tenantId, Guid postId, Guid userId) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            PostId = postId,
            UserId = userId,
        };
}

public sealed class CommunityPostComment : BaseEntity
{
    private CommunityPostComment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid PostId { get; private set; }

    public Guid UserId { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public static CommunityPostComment Create(Guid id, Guid tenantId, Guid postId, Guid userId, string content) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            PostId = postId,
            UserId = userId,
            Content = content,
        };
}

public sealed class CommunityFollow : BaseEntity
{
    private CommunityFollow()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid FollowerUserId { get; private set; }

    public Guid FollowingUserId { get; private set; }

    public static CommunityFollow? Create(Guid id, Guid tenantId, Guid followerUserId, Guid followingUserId)
    {
        if (followerUserId == followingUserId)
        {
            return null;
        }

        return new CommunityFollow
        {
            Id = id,
            TenantId = tenantId,
            FollowerUserId = followerUserId,
            FollowingUserId = followingUserId,
        };
    }
}

public sealed class CommunityReport : BaseEntity
{
    private CommunityReport()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ReporterUserId { get; private set; }

    public CommunityReportTarget TargetType { get; private set; }

    public Guid TargetId { get; private set; }

    public CommunityReportReason Reason { get; private set; }

    public string? Description { get; private set; }

    public CommunityReportStatus Status { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTime? ReviewedAt { get; private set; }

    public string? Resolution { get; private set; }

    public static CommunityReport Open(Guid id, Guid tenantId, Guid reporterUserId, CommunityReportTarget targetType, Guid targetId, CommunityReportReason reason, string? description) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            ReporterUserId = reporterUserId,
            TargetType = targetType,
            TargetId = targetId,
            Reason = reason,
            Description = description,
            Status = CommunityReportStatus.Open,
        };

    public void Resolve(Guid reviewerId, string resolution, DateTime utcNow)
    {
        Status = CommunityReportStatus.Resolved;
        ReviewedBy = reviewerId;
        ReviewedAt = utcNow;
        Resolution = resolution.Length <= 64 ? resolution : resolution[..64];
    }
}

public sealed class CommunityBlock : BaseEntity
{
    private CommunityBlock()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ActorUserId { get; private set; }

    public Guid TargetUserId { get; private set; }

    public CommunityBlockKind Kind { get; private set; }

    public static CommunityBlock? Create(Guid id, Guid tenantId, Guid actorUserId, Guid targetUserId, CommunityBlockKind kind)
    {
        if (actorUserId == targetUserId)
        {
            return null;
        }

        return new CommunityBlock
        {
            Id = id,
            TenantId = tenantId,
            ActorUserId = actorUserId,
            TargetUserId = targetUserId,
            Kind = kind,
        };
    }
}
