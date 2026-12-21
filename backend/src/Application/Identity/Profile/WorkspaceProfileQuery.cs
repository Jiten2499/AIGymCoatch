using LifeFitAI.Application.Gym;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Gym;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Identity.Profile;

public sealed record MyWorkspaceProfile(
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Address,
    string? City,
    string? State,
    string? PostalCode,
    string? Country,
    string? FitnessGoal);

public sealed record GetMyWorkspaceProfileQuery : IRequest<Result<MyWorkspaceProfile>>;

public sealed class GetMyWorkspaceProfileQueryHandler : IRequestHandler<GetMyWorkspaceProfileQuery, Result<MyWorkspaceProfile>>
{
    private readonly ICurrentActor _actor;
    private readonly IUserAccountRepository _users;
    private readonly IPeopleRepository _people;
    private readonly IBusinessProfileRepository _businesses;

    public GetMyWorkspaceProfileQueryHandler(
        ICurrentActor actor,
        IUserAccountRepository users,
        IPeopleRepository people,
        IBusinessProfileRepository businesses)
    {
        _actor = actor;
        _users = users;
        _people = people;
        _businesses = businesses;
    }

    public async Task<Result<MyWorkspaceProfile>> Handle(GetMyWorkspaceProfileQuery request, CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId)
        {
            return Result.Failure<MyWorkspaceProfile>(IdentityErrors.InvalidCredentials);
        }

        var user = await _users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<MyWorkspaceProfile>(IdentityErrors.InvalidCredentials);
        }

        MemberProfile? member = null;
        StaffProfile? staff = null;
        BusinessProfile? business = null;
        if (_actor.TenantId is Guid tenantId)
        {
            member = await _people.GetMemberByUserAsync(tenantId, userId, cancellationToken).ConfigureAwait(false);
            staff = await _people.GetStaffByUserAsync(tenantId, userId, cancellationToken).ConfigureAwait(false);
            business = await _businesses.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success(new MyWorkspaceProfile(
            FirstNonEmpty(member?.FirstName, user.FirstName) ?? string.Empty,
            FirstNonEmpty(member?.LastName, user.LastName) ?? string.Empty,
            user.Email,
            FirstNonEmpty(member?.Phone, user.Phone),
            member?.DateOfBirth ?? staff?.DateOfBirth,
            FirstNonEmpty(member?.Gender, staff?.Gender),
            FirstNonEmpty(member?.Address, staff?.Address),
            NullIfEmpty(member?.City),
            NullIfEmpty(member?.State),
            NullIfEmpty(member?.PostalCode),
            NullIfEmpty(business?.Country),
            MapFitnessGoal(member?.FitnessGoal)));
    }

    private static string? FirstNonEmpty(string? preferred, string? fallback) =>
        NullIfEmpty(preferred) ?? NullIfEmpty(fallback);

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? MapFitnessGoal(FitnessGoalType? goal) => goal switch
    {
        FitnessGoalType.FatLoss => "FatLoss",
        FitnessGoalType.MuscleGain => "MuscleGain",
        FitnessGoalType.Strength => "Strength",
        FitnessGoalType.Endurance => "Endurance",
        FitnessGoalType.GeneralFitness => "GeneralFitness",
        FitnessGoalType.WeightMaintenance => "WeightMaintenance",
        _ => null,
    };
}
