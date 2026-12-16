using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Community;

public sealed record ListCommunityFollowingQuery(int Take) : IRequest<Result<CommunityFollowingPage>>;

public sealed class ListCommunityFollowingHandler : IRequestHandler<ListCommunityFollowingQuery, Result<CommunityFollowingPage>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly ICommunityStore _store;

    public ListCommunityFollowingHandler(IOperationGuard guard, ICurrentActor actor, ICommunityStore store)
    {
        _guard = guard;
        _actor = actor;
        _store = store;
    }

    public async Task<Result<CommunityFollowingPage>> Handle(ListCommunityFollowingQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.CommunityRead, FeatureCodes.Community, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityFollowingPage>(scope.Error);
        }

        return Result.Success(await _store.FollowingAsync(scope.Value.TenantId, scope.Value.UserId, request.Take, cancellationToken).ConfigureAwait(false));
    }
}
