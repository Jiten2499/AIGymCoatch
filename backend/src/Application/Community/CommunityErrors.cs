using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Community;

public static class CommunityErrors
{
    public static readonly Error NotFound = new("community.not_found", "That community item was not found.");

    public static readonly Error Forbidden = new("community.forbidden", "You cannot change this community item.");

    public static readonly Error InvalidCaption = new("community.invalid_caption", "The caption is empty or longer than 500 characters.");

    public static readonly Error InvalidComment = new("community.invalid_comment", "The comment is empty or longer than 300 characters.");

    public static readonly Error EmptyPost = new("community.empty_post", "Add a caption or a verified workout, record, or achievement.");

    public static readonly Error InvalidWorkout = new("community.invalid_workout", "That completed workout cannot be shared.");

    public static readonly Error InvalidRecord = new("community.invalid_record", "That personal record is not on your account.");

    public static readonly Error InvalidAchievement = new("community.invalid_achievement", "That achievement is not verified.");

    public static readonly Error InvalidMedia = new("community.invalid_media", "Choose a JPEG, PNG, or WebP image under 8 MB.");

    public static readonly Error SelfFollow = new("community.self_follow", "You cannot follow yourself.");

    public static readonly Error Blocked = new("community.blocked", "This member is not available.");

    public static readonly Error InvalidReport = new("community.invalid_report", "Choose a valid report reason.");
}
