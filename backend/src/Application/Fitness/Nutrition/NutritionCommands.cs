using FluentValidation;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record GetNutritionProfileQuery : IRequest<Result<NutritionProfileResponse>>;

public sealed record SaveNutritionProfileCommand(decimal DailyCalorieTarget, decimal ProteinTarget, decimal CarbTarget, decimal FatTarget, DietaryPreference DietaryPreference, int MealFrequency, int? WaterTargetMl) : IRequest<Result<NutritionProfileResponse>>;

public sealed class SaveNutritionProfileCommandValidator : AbstractValidator<SaveNutritionProfileCommand>
{
    public SaveNutritionProfileCommandValidator()
    {
        RuleFor(command => command.DailyCalorieTarget).InclusiveBetween(800, 6000);
        RuleFor(command => command.ProteinTarget).GreaterThanOrEqualTo(0);
        RuleFor(command => command.CarbTarget).GreaterThanOrEqualTo(0);
        RuleFor(command => command.FatTarget).GreaterThanOrEqualTo(0);
        RuleFor(command => command.MealFrequency).InclusiveBetween(1, 8);
        RuleFor(command => command.WaterTargetMl).InclusiveBetween(500, 8000).When(command => command.WaterTargetMl.HasValue);
    }
}

public sealed class NutritionProfileHandler :
    IRequestHandler<GetNutritionProfileQuery, Result<NutritionProfileResponse>>,
    IRequestHandler<SaveNutritionProfileCommand, Result<NutritionProfileResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly INutritionRepository _nutrition;
    private readonly IUnitOfWork _unitOfWork;

    public NutritionProfileHandler(IOperationGuard guard, ICurrentActor actor, INutritionRepository nutrition, IUnitOfWork unitOfWork)
    {
        _guard = guard;
        _actor = actor;
        _nutrition = nutrition;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<NutritionProfileResponse>> Handle(GetNutritionProfileQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionProfileResponse>(scope.Error);
        }

        var profile = await _nutrition.GetProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            profile = NutritionProfile.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId);
            await _nutrition.AddProfileAsync(profile, cancellationToken).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return Result.Success(Map(profile));
    }

    public async Task<Result<NutritionProfileResponse>> Handle(SaveNutritionProfileCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionProfileResponse>(scope.Error);
        }

        var profile = await _nutrition.GetProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            profile = NutritionProfile.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId);
            await _nutrition.AddProfileAsync(profile, cancellationToken).ConfigureAwait(false);
        }

        profile.Update(request.DailyCalorieTarget, request.ProteinTarget, request.CarbTarget, request.FatTarget, request.DietaryPreference, request.MealFrequency, request.WaterTargetMl);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(Map(profile));
    }

    internal static NutritionProfileResponse Map(NutritionProfile profile) =>
        new(profile.Id, profile.DailyCalorieTarget, profile.ProteinTarget, profile.CarbTarget, profile.FatTarget, profile.DietaryPreference, profile.MealFrequency, profile.WaterTargetMl);
}

public sealed record ListNutritionLogsQuery(DateOnly? Date, int Page, int PageSize) : IRequest<Result<PageResult<NutritionLogResponse>>>;

public sealed record CreateNutritionLogCommand(DateOnly LogDate, MealType MealType, string FoodName, decimal Quantity, string Unit, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, NutritionLogSource Source, string? Notes, string? ClientRequestId) : IRequest<Result<NutritionLogResponse>>;

public sealed class CreateNutritionLogCommandValidator : AbstractValidator<CreateNutritionLogCommand>
{
    public CreateNutritionLogCommandValidator()
    {
        RuleFor(command => command.FoodName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Unit).NotEmpty().MaximumLength(32);
        RuleFor(command => command.Quantity).GreaterThan(0);
        RuleFor(command => command.Calories).GreaterThanOrEqualTo(0).LessThanOrEqualTo(10000);
        RuleFor(command => command.Protein).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
        RuleFor(command => command.Carbohydrates).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
        RuleFor(command => command.Fat).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
        RuleFor(command => command.ClientRequestId).MaximumLength(64).When(command => command.ClientRequestId is not null);
        RuleFor(command => command.Notes).MaximumLength(500).When(command => command.Notes is not null);
    }
}

public sealed record UpdateNutritionLogCommand(Guid Id, MealType MealType, string FoodName, decimal Quantity, string Unit, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, string? Notes) : IRequest<Result<NutritionLogResponse>>;

public sealed class UpdateNutritionLogCommandValidator : AbstractValidator<UpdateNutritionLogCommand>
{
    public UpdateNutritionLogCommandValidator()
    {
        RuleFor(command => command.FoodName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Unit).NotEmpty().MaximumLength(32);
        RuleFor(command => command.Quantity).GreaterThan(0);
        RuleFor(command => command.Calories).GreaterThanOrEqualTo(0);
        RuleFor(command => command.Protein).GreaterThanOrEqualTo(0);
        RuleFor(command => command.Carbohydrates).GreaterThanOrEqualTo(0);
        RuleFor(command => command.Fat).GreaterThanOrEqualTo(0);
    }
}

public sealed record DeleteNutritionLogCommand(Guid Id) : IRequest<Result>;

public sealed record GetNutritionSummaryQuery(DateOnly Date) : IRequest<Result<NutritionSummaryResponse>>;

public sealed class NutritionLogHandler :
    IRequestHandler<ListNutritionLogsQuery, Result<PageResult<NutritionLogResponse>>>,
    IRequestHandler<CreateNutritionLogCommand, Result<NutritionLogResponse>>,
    IRequestHandler<UpdateNutritionLogCommand, Result<NutritionLogResponse>>,
    IRequestHandler<DeleteNutritionLogCommand, Result>,
    IRequestHandler<GetNutritionSummaryQuery, Result<NutritionSummaryResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly INutritionRepository _nutrition;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public NutritionLogHandler(IOperationGuard guard, ICurrentActor actor, INutritionRepository nutrition, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _nutrition = nutrition;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<PageResult<NutritionLogResponse>>> Handle(ListNutritionLogsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<PageResult<NutritionLogResponse>>(scope.Error);
        }

        var page = await _nutrition.ListLogsAsync(scope.Value.TenantId, scope.Value.UserId, request.Date, new PageQuery(request.Page, request.PageSize), cancellationToken).ConfigureAwait(false);
        return Result.Success(new PageResult<NutritionLogResponse>(page.Items.Select(Map).ToArray(), page.Page, page.PageSize, page.TotalCount));
    }

    public async Task<Result<NutritionLogResponse>> Handle(CreateNutritionLogCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionLogResponse>(scope.Error);
        }

        if (!string.IsNullOrWhiteSpace(request.ClientRequestId))
        {
            var existing = await _nutrition.FindLogByClientRequestAsync(scope.Value.TenantId, scope.Value.UserId, request.ClientRequestId.Trim(), cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                return Result.Success(Map(existing));
            }
        }

        var log = NutritionLog.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, request.LogDate, request.MealType, request.FoodName, request.Quantity, request.Unit, request.Calories, request.Protein, request.Carbohydrates, request.Fat, _clock.UtcNow, request.Source, request.Notes, request.ClientRequestId);
        await _nutrition.AddLogAsync(log, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(Map(log));
    }

    public async Task<Result<NutritionLogResponse>> Handle(UpdateNutritionLogCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionLogResponse>(scope.Error);
        }

        var log = await _nutrition.GetLogAsync(scope.Value.TenantId, scope.Value.UserId, request.Id, cancellationToken).ConfigureAwait(false);
        if (log is null)
        {
            return Result.Failure<NutritionLogResponse>(FitnessErrors.NotFound);
        }

        log.Update(request.MealType, request.FoodName, request.Quantity, request.Unit, request.Calories, request.Protein, request.Carbohydrates, request.Fat, request.Notes, _clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(Map(log));
    }

    public async Task<Result> Handle(DeleteNutritionLogCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        var log = await _nutrition.GetLogAsync(scope.Value.TenantId, scope.Value.UserId, request.Id, cancellationToken).ConfigureAwait(false);
        if (log is null)
        {
            return Result.Failure(FitnessErrors.NotFound);
        }

        log.SoftDelete(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<NutritionSummaryResponse>> Handle(GetNutritionSummaryQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionSummaryResponse>(scope.Error);
        }

        return Result.Success(await _nutrition.SummarizeDayAsync(scope.Value.TenantId, scope.Value.UserId, request.Date, cancellationToken).ConfigureAwait(false));
    }

    internal static NutritionLogResponse Map(NutritionLog log) =>
        new(log.Id, log.LogDate, log.MealType, log.FoodName, log.Quantity, log.Unit, log.Calories, log.Protein, log.Carbohydrates, log.Fat, log.Source, log.Notes);
}
