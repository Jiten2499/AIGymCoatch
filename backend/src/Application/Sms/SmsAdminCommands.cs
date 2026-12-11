using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Sms;

public sealed record SmsDeliveryLogResponse(
    Guid Id,
    Guid TenantId,
    string RecipientMasked,
    string TemplateCode,
    string Provider,
    string Status,
    string Classification,
    int AttemptCount,
    string? ProviderMessageId,
    string? FailureCode,
    string? FailureReason,
    DateTime QueuedAt,
    DateTime? SubmittedAt,
    DateTime? DeliveredAt);

public sealed record SmsDeliveryPage(IReadOnlyList<SmsDeliveryLogResponse> Items, int TotalCount, int Page, int PageSize);

public sealed record ListSmsDeliveryLogsQuery(string? Status, string? TemplateCode, int Page, int PageSize)
    : IRequest<Result<SmsDeliveryPage>>;

public sealed class ListSmsDeliveryLogsQueryValidator : AbstractValidator<ListSmsDeliveryLogsQuery>
{
    public ListSmsDeliveryLogsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class SmsDeliveryLogsHandler : IRequestHandler<ListSmsDeliveryLogsQuery, Result<SmsDeliveryPage>>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly ISmsDeliveryQuery _query;

    public SmsDeliveryLogsHandler(
        ICurrentActor actor,
        IRoleRepository roles,
        IPermissionService permissions,
        ISmsDeliveryQuery query)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _query = query;
    }

    public async Task<Result<SmsDeliveryPage>> Handle(ListSmsDeliveryLogsQuery request, CancellationToken cancellationToken)
    {
        if (await PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<SmsDeliveryPage>(denied.Error);
        }

        var (items, total) = await _query.ListAsync(request.Status, request.TemplateCode, request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return Result.Success(new SmsDeliveryPage(items, total, request.Page, request.PageSize));
    }
}

public interface ISmsDeliveryQuery
{
    Task<(IReadOnlyList<SmsDeliveryLogResponse> Items, int Total)> ListAsync(
        string? status,
        string? templateCode,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
