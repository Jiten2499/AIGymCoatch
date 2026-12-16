namespace LifeFitAI.Domain.Community;

public enum CommunityPostType
{
    General = 1,
    Workout = 2,
    PersonalRecord = 3,
    Achievement = 4,
}

public enum CommunityPostStatus
{
    Published = 1,
    Hidden = 2,
    Removed = 3,
}

public enum CommunityReportTarget
{
    Post = 1,
    Comment = 2,
}

public enum CommunityReportReason
{
    Inappropriate = 1,
    Harassment = 2,
    Spam = 3,
    FakeAchievement = 4,
    Misleading = 5,
    Other = 6,
}

public enum CommunityReportStatus
{
    Open = 1,
    Resolved = 2,
}

public enum CommunityBlockKind
{
    Mute = 1,
    Block = 2,
}
