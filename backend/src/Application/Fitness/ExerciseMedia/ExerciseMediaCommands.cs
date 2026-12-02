using FluentValidation;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Storage;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.ExerciseMedia;

public sealed record UploadExerciseMediaCommand(
    Guid ExerciseId,
    ExerciseMediaType MediaType,
    string FileName,
    string ContentType,
    Stream Content,
    long ContentLength,
    int? DurationSeconds) : IRequest<Result<ExerciseMediaResponse>>;

public sealed class UploadExerciseMediaCommandValidator : AbstractValidator<UploadExerciseMediaCommand>
{
    public UploadExerciseMediaCommandValidator()
    {
        RuleFor(command => command.ExerciseId).NotEmpty();
        RuleFor(command => command.FileName).NotEmpty().MaximumLength(260);
        RuleFor(command => command.ContentType).NotEmpty().MaximumLength(100);
        RuleFor(command => command.ContentLength).GreaterThan(0);
        RuleFor(command => command.DurationSeconds).GreaterThanOrEqualTo(0).When(command => command.DurationSeconds.HasValue);
    }
}

public sealed class UploadExerciseMediaCommandHandler : IRequestHandler<UploadExerciseMediaCommand, Result<ExerciseMediaResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;
    private readonly IPlatformGoogleDriveAccess _driveAccess;
    private readonly IGoogleDriveApiClient _drive;
    private readonly IUnitOfWork _unitOfWork;

    public UploadExerciseMediaCommandHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        IFitnessRepository fitness,
        IExerciseMediaRepository media,
        IPlatformGoogleDriveAccess driveAccess,
        IGoogleDriveApiClient drive,
        IUnitOfWork unitOfWork)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
        _driveAccess = driveAccess;
        _drive = drive;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ExerciseMediaResponse>> Handle(UploadExerciseMediaCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ExerciseMediaResponse>(scope.Error);
        }

        if (!ExerciseMediaLimits.IsAllowed(request.MediaType, request.ContentType, request.FileName, request.ContentLength))
        {
            return Result.Failure<ExerciseMediaResponse>(
                request.ContentLength > (request.MediaType == ExerciseMediaType.Video ? ExerciseMediaLimits.MaxVideoBytes : ExerciseMediaLimits.MaxThumbnailBytes)
                    ? FitnessErrors.MediaTooLarge
                    : FitnessErrors.MediaInvalid);
        }

        var exercise = await _fitness.GetExerciseAsync(scope.Value.TenantId, request.ExerciseId, cancellationToken).ConfigureAwait(false);
        if (exercise is null)
        {
            return Result.Failure<ExerciseMediaResponse>(FitnessErrors.NotFound);
        }

        var access = await _driveAccess.OpenAsync(cancellationToken).ConfigureAwait(false);
        if (access.IsFailure)
        {
            return Result.Failure<ExerciseMediaResponse>(access.Error);
        }

        var root = access.Value.Connection.OtherFolderId ?? access.Value.Connection.RootFolderId;
        if (string.IsNullOrWhiteSpace(root))
        {
            return Result.Failure<ExerciseMediaResponse>(StorageErrors.NotConnected);
        }

        var folder = await _drive.EnsureNestedFolderAsync(
            access.Value.AccessToken,
            root,
            ["Media", "ExerciseLibrary", exercise.MuscleGroup.ToString(), SanitizeFolder(exercise.Name)],
            cancellationToken).ConfigureAwait(false);
        if (folder.IsFailure)
        {
            return Result.Failure<ExerciseMediaResponse>(folder.Error);
        }

        var fileName = StorageKeys.SanitizeFileName(request.FileName);
        var uploaded = await _drive.UploadFromStreamAsync(
            access.Value.AccessToken,
            folder.Value,
            fileName,
            request.ContentType,
            request.Content,
            request.ContentLength,
            cancellationToken).ConfigureAwait(false);
        if (uploaded.IsFailure)
        {
            return Result.Failure<ExerciseMediaResponse>(uploaded.Error);
        }

        var media = Domain.Fitness.ExerciseMedia.Create(
            Guid.NewGuid(),
            exercise.Id,
            request.MediaType,
            uploaded.Value.ExternalFileId,
            uploaded.Value.ParentFolderId,
            fileName,
            request.ContentType,
            uploaded.Value.FileSize,
            request.DurationSeconds,
            isPrimary: false,
            displayOrder: 0);
        await _media.AddAsync(media, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(ExerciseMediaLimits.ToResponse(media));
    }

    private static string SanitizeFolder(string name)
    {
        var cleaned = new string(name.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_').ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "Exercise" : cleaned;
    }
}

public sealed record ListExerciseMediaQuery(Guid ExerciseId) : IRequest<Result<IReadOnlyList<ExerciseMediaResponse>>>;

public sealed class ListExerciseMediaQueryHandler : IRequestHandler<ListExerciseMediaQuery, Result<IReadOnlyList<ExerciseMediaResponse>>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;

    public ListExerciseMediaQueryHandler(IOperationGuard guard, ICurrentActor actor, IFitnessRepository fitness, IExerciseMediaRepository media)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
    }

    public async Task<Result<IReadOnlyList<ExerciseMediaResponse>>> Handle(ListExerciseMediaQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ExerciseMediaResponse>>(scope.Error);
        }

        if (await _fitness.GetExerciseAsync(scope.Value.TenantId, request.ExerciseId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result.Failure<IReadOnlyList<ExerciseMediaResponse>>(FitnessErrors.NotFound);
        }

        var rows = await _media.ListForExerciseAsync(request.ExerciseId, cancellationToken).ConfigureAwait(false);
        return Result.Success<IReadOnlyList<ExerciseMediaResponse>>(rows.Select(ExerciseMediaLimits.ToResponse).ToArray());
    }
}

public sealed record GetExerciseMediaQuery(Guid MediaId) : IRequest<Result<ExerciseMediaResponse>>;

public sealed class GetExerciseMediaQueryHandler : IRequestHandler<GetExerciseMediaQuery, Result<ExerciseMediaResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;

    public GetExerciseMediaQueryHandler(IOperationGuard guard, ICurrentActor actor, IFitnessRepository fitness, IExerciseMediaRepository media)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
    }

    public async Task<Result<ExerciseMediaResponse>> Handle(GetExerciseMediaQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ExerciseMediaResponse>(scope.Error);
        }

        var media = await _media.GetAsync(request.MediaId, cancellationToken).ConfigureAwait(false);
        if (media is null)
        {
            return Result.Failure<ExerciseMediaResponse>(FitnessErrors.NotFound);
        }

        if (await _fitness.GetExerciseAsync(scope.Value.TenantId, media.ExerciseId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result.Failure<ExerciseMediaResponse>(FitnessErrors.NotFound);
        }

        return Result.Success(ExerciseMediaLimits.ToResponse(media));
    }
}
