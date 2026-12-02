using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.ExerciseMedia;
using LifeFitAI.Application.Storage;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeFitAI.Api.Controllers;

[Authorize]
public sealed class ExerciseMediaController : ApiControllerBase
{
    private readonly IPlatformGoogleDriveAccess _driveAccess;
    private readonly IGoogleDriveApiClient _drive;

    public ExerciseMediaController(MediatR.ISender sender, IPlatformGoogleDriveAccess driveAccess, IGoogleDriveApiClient drive)
        : base(sender)
    {
        _driveAccess = driveAccess;
        _drive = drive;
    }

    [HttpPost("exercises/{exerciseId:guid}/media")]
    [RequiresPermission(PermissionCodes.ExerciseManage)]
    [RequestSizeLimit(ExerciseMediaLimits.MaxVideoBytes + 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ExerciseMediaLimits.MaxVideoBytes + 1024)]
    public async Task<IActionResult> Upload(Guid exerciseId, IFormFile? file, [FromForm] string mediaType, [FromForm] int? durationSeconds, CancellationToken cancellationToken)
    {
        if (file is null || file.Length <= 0)
        {
            return Result.Failure(FitnessErrors.MediaInvalid).ToActionResult();
        }

        if (!Enum.TryParse<ExerciseMediaType>(mediaType, ignoreCase: true, out var type))
        {
            return Result.Failure(FitnessErrors.MediaInvalid).ToActionResult();
        }

        var contentType = string.IsNullOrWhiteSpace(file.ContentType) || file.ContentType.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase)
            ? InferContentType(file.FileName, type)
            : file.ContentType;

        await using var stream = file.OpenReadStream();
        return (await Sender.Send(
            new UploadExerciseMediaCommand(exerciseId, type, file.FileName, contentType, stream, file.Length, durationSeconds),
            cancellationToken)).ToActionResult();
    }

    private static string InferContentType(string fileName, ExerciseMediaType type)
    {
        var extension = Path.GetExtension(fileName);
        if (type == ExerciseMediaType.Video)
        {
            return "video/mp4";
        }

        return extension.ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg",
        };
    }

    [HttpGet("exercises/{exerciseId:guid}/media")]
    [RequiresPermission(PermissionCodes.ExerciseRead)]
    public async Task<IActionResult> List(Guid exerciseId, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListExerciseMediaQuery(exerciseId), cancellationToken)).ToActionResult();

    [HttpGet("exercise-media/{mediaId:guid}")]
    [RequiresPermission(PermissionCodes.ExerciseRead)]
    public async Task<IActionResult> Get(Guid mediaId, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetExerciseMediaQuery(mediaId), cancellationToken)).ToActionResult();

    [HttpPut("exercise-media/{mediaId:guid}")]
    [RequiresPermission(PermissionCodes.ExerciseManage)]
    public async Task<IActionResult> Update(Guid mediaId, UpdateExerciseMediaRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new UpdateExerciseMediaCommand(mediaId, request.DurationSeconds, request.DisplayOrder), cancellationToken)).ToActionResult();

    [HttpPut("exercise-media/{mediaId:guid}/publish")]
    [RequiresPermission(PermissionCodes.ExerciseManage)]
    public async Task<IActionResult> Publish(Guid mediaId, CancellationToken cancellationToken) =>
        (await Sender.Send(new PublishExerciseMediaCommand(mediaId), cancellationToken)).ToActionResult();

    [HttpDelete("exercise-media/{mediaId:guid}")]
    [RequiresPermission(PermissionCodes.ExerciseManage)]
    public async Task<IActionResult> Archive(Guid mediaId, CancellationToken cancellationToken) =>
        (await Sender.Send(new ArchiveExerciseMediaCommand(mediaId), cancellationToken)).ToActionResult();

    [HttpGet("exercise-media/{mediaId:guid}/stream")]
    [RequiresPermission(PermissionCodes.ExerciseRead)]
    public Task Stream(Guid mediaId, CancellationToken cancellationToken) =>
        ProxyMediaAsync(mediaId, expectVideo: true, cancellationToken);

    [HttpGet("exercise-media/{mediaId:guid}/content")]
    [RequiresPermission(PermissionCodes.ExerciseRead)]
    public Task Content(Guid mediaId, CancellationToken cancellationToken) =>
        ProxyMediaAsync(mediaId, expectVideo: false, cancellationToken);

    private async Task ProxyMediaAsync(Guid mediaId, bool expectVideo, CancellationToken cancellationToken)
    {
        var resolved = await Sender.Send(new ResolveExerciseMediaStreamQuery(mediaId, RequirePublished: true), cancellationToken).ConfigureAwait(false);
        if (resolved.IsFailure)
        {
            var failure = resolved.ToActionResult();
            await failure.ExecuteResultAsync(ControllerContext).ConfigureAwait(false);
            return;
        }

        var media = resolved.Value;
        if ((expectVideo && media.MediaType != ExerciseMediaType.Video)
            || (!expectVideo && media.MediaType != ExerciseMediaType.Thumbnail))
        {
            await Result.Failure(FitnessErrors.MediaInvalid).ToActionResult().ExecuteResultAsync(ControllerContext).ConfigureAwait(false);
            return;
        }

        var access = await _driveAccess.OpenAsync(cancellationToken).ConfigureAwait(false);
        if (access.IsFailure)
        {
            await access.ToActionResult().ExecuteResultAsync(ControllerContext).ConfigureAwait(false);
            return;
        }

        var range = Request.Headers.Range.ToString();
        var opened = await _drive.OpenDownloadAsync(
            access.Value.AccessToken,
            media.ProviderFileId,
            string.IsNullOrWhiteSpace(range) ? null : range,
            cancellationToken).ConfigureAwait(false);
        if (opened.IsFailure)
        {
            await opened.ToActionResult().ExecuteResultAsync(ControllerContext).ConfigureAwait(false);
            return;
        }

        await using var download = opened.Value;
        Response.StatusCode = (int)download.StatusCode;
        Response.ContentType = download.ContentType ?? media.ContentType;
        Response.Headers.AcceptRanges = "bytes";
        if (!string.IsNullOrWhiteSpace(download.ContentRange))
        {
            Response.Headers.ContentRange = download.ContentRange;
        }

        if (download.ContentLength is long length)
        {
            Response.ContentLength = length;
        }

        await download.Content.CopyToAsync(Response.Body, cancellationToken).ConfigureAwait(false);
    }
}

public sealed record UpdateExerciseMediaRequest(int? DurationSeconds, int DisplayOrder);
