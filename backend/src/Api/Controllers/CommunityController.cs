using LifeFitAI.Api.Contracts;
using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Community;
using LifeFitAI.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LifeFitAI.Api.Controllers;

[Authorize]
public sealed class CommunityController : ApiControllerBase
{
    public CommunityController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("community/feed")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> Feed(string? type, string? cursor, int? take, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetCommunityFeedQuery(type ?? "for-you", cursor, take ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("community/posts/{id:guid}")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> Post(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetCommunityPostQuery(id), cancellationToken)).ToActionResult();

    [HttpPost("community/posts")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Create(CreateCommunityPostRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new CreateCommunityPostCommand(request.PostType, request.Caption, request.WorkoutSessionId, request.ExerciseId, request.AchievementKey, request.ShareName, request.ShareDuration, request.ShareExercises, request.ShareSets, request.ShareMuscles, request.ClientRequestId), cancellationToken)).ToActionResult();

    [HttpPut("community/posts/{id:guid}")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Update(Guid id, UpdateCommunityPostRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new UpdateCommunityPostCommand(id, request.Caption), cancellationToken)).ToActionResult();

    [HttpDelete("community/posts/{id:guid}")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new DeleteCommunityPostCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("community/posts/{id:guid}/media")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    [RequestSizeLimit(CommunityPostHandler.MaxImageBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CommunityPostHandler.MaxImageBytes)]
    public async Task<IActionResult> AttachMedia(Guid id, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest();
        }

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return (await Sender.Send(new AttachCommunityMediaCommand(id, file.FileName, file.ContentType, buffer.ToArray()), cancellationToken)).ToActionResult();
    }

    [HttpDelete("community/posts/{id:guid}/media")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    public async Task<IActionResult> RemoveMedia(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new RemoveCommunityMediaCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("community/media/{id:guid}")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> Media(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new GetCommunityMediaQuery(id), cancellationToken);
        if (result.IsFailure)
        {
            return result.ToActionResult();
        }

        Response.Headers.CacheControl = "private, no-store";
        return File(result.Value.Content, result.Value.ContentType);
    }

    [HttpPost("community/posts/{id:guid}/like")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Like(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new ToggleCommunityLikeCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("community/posts/{id:guid}/comments")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> Comments(Guid id, string? cursor, int? take, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListCommunityCommentsQuery(id, cursor, take ?? 20), cancellationToken)).ToActionResult();

    [HttpPost("community/posts/{id:guid}/comments")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Comment(Guid id, CreateCommunityCommentRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new AddCommunityCommentCommand(id, request.Content), cancellationToken)).ToActionResult();

    [HttpDelete("community/comments/{id:guid}")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> DeleteComment(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new DeleteCommunityCommentCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("community/members")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> Members(string? term, CancellationToken cancellationToken) =>
        (await Sender.Send(new SearchCommunityMembersQuery(term), cancellationToken)).ToActionResult();

    [HttpGet("community/following")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> Following(int? take, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListCommunityFollowingQuery(take ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("community/members/{id:guid}")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> Member(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetCommunityProfileQuery(id), cancellationToken)).ToActionResult();

    [HttpGet("community/members/{id:guid}/posts")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> MemberPosts(Guid id, bool? achievements, string? cursor, int? take, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListCommunityMemberPostsQuery(id, achievements == true, cursor, take ?? 20), cancellationToken)).ToActionResult();

    [HttpPost("community/members/{id:guid}/follow")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Follow(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new FollowCommunityMemberCommand(id), cancellationToken)).ToActionResult();

    [HttpDelete("community/members/{id:guid}/follow")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Unfollow(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new UnfollowCommunityMemberCommand(id), cancellationToken)).ToActionResult();

    [HttpPut("community/members/{id:guid}/block")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Block(Guid id, SetCommunityBlockRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new SetCommunityBlockCommand(id, request.Kind, request.Enabled), cancellationToken)).ToActionResult();

    [HttpGet("community/share-options")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    public async Task<IActionResult> ShareOptions(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetCommunityShareOptionsQuery(), cancellationToken)).ToActionResult();

    [HttpGet("community/notifications")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> Notifications(string? cursor, int? take, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListCommunityNotificationsQuery(cursor, take ?? 20), cancellationToken)).ToActionResult();

    [HttpPost("community/notifications/read-all")]
    [RequiresPermission(PermissionCodes.CommunityRead)]
    public async Task<IActionResult> ReadAll(CancellationToken cancellationToken) =>
        (await Sender.Send(new MarkCommunityNotificationsReadCommand(), cancellationToken)).ToActionResult();

    [HttpPost("community/reports")]
    [RequiresPermission(PermissionCodes.CommunityPost)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Report(CreateCommunityReportRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new CreateCommunityReportCommand(request.TargetType, request.TargetId, request.Reason, request.Description), cancellationToken)).ToActionResult();

    [HttpGet("community/reports")]
    [RequiresPermission(PermissionCodes.CommunityModerate)]
    public async Task<IActionResult> Reports(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListCommunityReportsQuery(), cancellationToken)).ToActionResult();

    [HttpPost("community/reports/{id:guid}/resolve")]
    [RequiresPermission(PermissionCodes.CommunityModerate)]
    [EnableRateLimiting("community")]
    public async Task<IActionResult> Resolve(Guid id, ResolveCommunityReportRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new ResolveCommunityReportCommand(id, request.Action), cancellationToken)).ToActionResult();
}
