using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Platform;
using LifeFitAI.SharedKernel.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeFitAI.Api.Controllers;

public sealed class GrowFitReleaseController : ApiControllerBase
{
    public GrowFitReleaseController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("growfit/releases")]
    [AllowAnonymous]
    public async Task<IActionResult> PublicRelease(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetPublicGrowFitReleaseQuery(), cancellationToken)).ToActionResult();

    [HttpGet("growfit/releases/{platform}/file")]
    [AllowAnonymous]
    public async Task<IActionResult> Download(string platform, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new DownloadPublicGrowFitBuildQuery(platform), cancellationToken);
        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName, enableRangeProcessing: true)
            : result.ToActionResult();
    }

    [HttpGet("platform/growfit/builds")]
    [Authorize]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListGrowFitBuildsQuery(), cancellationToken)).ToActionResult();

    [HttpPost("platform/growfit/builds")]
    [Authorize]
    [RequestSizeLimit(GrowFitBuildLimits.MaxUploadBytes + 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = GrowFitBuildLimits.MaxUploadBytes + 1024)]
    public async Task<IActionResult> Upload(
        IFormFile? file,
        [FromForm] string platform,
        [FromForm] string versionName,
        [FromForm] int versionCode,
        [FromForm] string? releaseNotes,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length <= 0)
        {
            return Result.Failure(new Error("growfit.file_invalid", "Choose an app package to upload.")).ToActionResult();
        }

        await using var stream = file.OpenReadStream();
        return (await Sender.Send(
            new UploadGrowFitBuildCommand(platform, versionName, versionCode, file.FileName, file.ContentType, stream, file.Length, releaseNotes),
            cancellationToken)).ToActionResult();
    }

    [HttpPost("platform/growfit/builds/{id:guid}/publish")]
    [Authorize]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new SetGrowFitBuildPublishedCommand(id, true), cancellationToken)).ToActionResult();

    [HttpPost("platform/growfit/builds/{id:guid}/unpublish")]
    [Authorize]
    public async Task<IActionResult> Unpublish(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new SetGrowFitBuildPublishedCommand(id, false), cancellationToken)).ToActionResult();

    [HttpPut("platform/growfit/settings")]
    [Authorize]
    public async Task<IActionResult> Settings(GrowFitReleaseSettingsBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new UpdateGrowFitReleaseSettingsCommand(body.IosInstallUrl), cancellationToken)).ToActionResult();
}

public sealed record GrowFitReleaseSettingsBody(string? IosInstallUrl);
