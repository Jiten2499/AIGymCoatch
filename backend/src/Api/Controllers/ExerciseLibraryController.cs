using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Fitness.ExerciseLibrary;
using LifeFitAI.SharedKernel.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeFitAI.Api.Controllers;

/// <summary>SuperAdmin-only common exercise library import. Authorization is enforced in the handler.</summary>
[Authorize]
public sealed class ExerciseLibraryController : ApiControllerBase
{
    private const long MaxUploadBytes = 2 * 1024 * 1024;

    public ExerciseLibraryController(MediatR.ISender sender)
        : base(sender)
    {
    }

    [HttpPost("exercises/library/import")]
    [RequestSizeLimit(MaxUploadBytes + 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes + 1024)]
    public async Task<IActionResult> Import(IFormFile? file, [FromQuery] bool dryRun, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return (await Sender.Send(new ImportExerciseLibraryCommand(null, dryRun), cancellationToken)).ToActionResult();
        }

        if (file.Length is <= 0 or > MaxUploadBytes)
        {
            return Result.Failure(ExerciseLibraryErrors.InvalidFile).ToActionResult();
        }

        await using var stream = file.OpenReadStream();
        return (await Sender.Send(new ImportExerciseLibraryCommand(stream, dryRun), cancellationToken)).ToActionResult();
    }
}
