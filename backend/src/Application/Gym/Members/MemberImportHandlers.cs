using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Gym;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Gym.Members;

public sealed class GetMemberImportTemplateQueryHandler : IRequestHandler<GetMemberImportTemplateQuery, Result<MemberImportFile>>
{
    private readonly IOperationGuard _guard;
    private readonly IMemberImportSpreadsheet _spreadsheet;

    public GetMemberImportTemplateQueryHandler(IOperationGuard guard, IMemberImportSpreadsheet spreadsheet)
    {
        _guard = guard;
        _spreadsheet = spreadsheet;
    }

    public async Task<Result<MemberImportFile>> Handle(GetMemberImportTemplateQuery request, CancellationToken cancellationToken)
    {
        var gate = await _guard.AllowAsync(PermissionCodes.MemberCreate, FeatureCodes.MemberManagement, cancellationToken).ConfigureAwait(false);
        if (gate.IsFailure)
        {
            return Result.Failure<MemberImportFile>(gate.Error);
        }

        return Result.Success(_spreadsheet.CreateTemplate());
    }
}

public sealed class ImportMembersCommandValidator : AbstractValidator<ImportMembersCommand>
{
    public ImportMembersCommandValidator() => RuleFor(command => command.Workbook).NotNull();
}

public sealed class ImportMembersCommandHandler : IRequestHandler<ImportMembersCommand, Result<MemberImportReport>>
{
    public const int MaxRows = 200;

    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IMemberImportSpreadsheet _spreadsheet;
    private readonly ISender _sender;
    private readonly IDateTimeProvider _clock;

    public ImportMembersCommandHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        IMemberImportSpreadsheet spreadsheet,
        ISender sender,
        IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _spreadsheet = spreadsheet;
        _sender = sender;
        _clock = clock;
    }

    public async Task<Result<MemberImportReport>> Handle(ImportMembersCommand request, CancellationToken cancellationToken)
    {
        var gate = await _guard.AllowAsync(PermissionCodes.MemberCreate, FeatureCodes.MemberManagement, cancellationToken).ConfigureAwait(false);
        if (gate.IsFailure || _actor.TenantId is null)
        {
            return Result.Failure<MemberImportReport>(gate.Error);
        }

        if (request.Workbook is null)
        {
            return Result.Failure<MemberImportReport>(GymErrors.ImportFileRequired);
        }

        var parsed = _spreadsheet.Parse(request.Workbook);
        if (parsed.IsFailure)
        {
            return Result.Failure<MemberImportReport>(parsed.Error);
        }

        var rows = parsed.Value;
        if (rows.Count == 0)
        {
            return Result.Failure<MemberImportReport>(GymErrors.ImportEmpty);
        }

        if (rows.Count > MaxRows)
        {
            return Result.Failure<MemberImportReport>(GymErrors.ImportTooLarge);
        }

        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var results = new List<MemberImportRowResult>(rows.Count);
        var invitations = 0;

        foreach (var row in rows)
        {
            var created = await _sender.Send(
                new CreateMemberCommand(
                    row.Email,
                    Password: null,
                    row.FirstName,
                    row.LastName,
                    row.Phone,
                    BranchId: null,
                    PlanId: null,
                    StartDate: null,
                    AutoRenew: false,
                    row.DateOfBirth,
                    row.Gender,
                    row.EmergencyContactName,
                    row.EmergencyContactPhone,
                    row.EmergencyContactRelationship,
                    row.Address,
                    row.City,
                    row.State,
                    row.PostalCode,
                    row.JoinDate ?? today,
                    row.FitnessGoal,
                    AssignedTrainerId: null,
                    ProfileStatus.Active,
                    AssignAppAccess: false,
                    AppSubscriptionId: null,
                    EnableBasicAppAccess: true,
                    InitialPayment: null,
                    PtPackageId: null,
                    SendActivationLink: true),
                cancellationToken).ConfigureAwait(false);

            if (created.IsFailure)
            {
                results.Add(new MemberImportRowResult(
                    row.RowNumber,
                    false,
                    row.Email,
                    null,
                    null,
                    created.Error.Code,
                    created.Error.Description));
                continue;
            }

            invitations++;
            results.Add(new MemberImportRowResult(
                row.RowNumber,
                true,
                row.Email,
                created.Value.MemberCode,
                created.Value.Id,
                null,
                null));
        }

        var succeeded = results.Count(item => item.Succeeded);
        return Result.Success(new MemberImportReport(rows.Count, succeeded, rows.Count - succeeded, invitations, results));
    }
}
