using System.Text;
using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.ContactEnquiries;

public sealed record ListContactEnquiriesQuery(string? Search, string? Status, string? EnquiryType, DateOnly? From, DateOnly? To, string? Sort, int Page, int PageSize) : IRequest<Result<ContactEnquiryList>>;

public sealed record GetContactEnquiryQuery(Guid Id) : IRequest<Result<ContactEnquiryDetail>>;

public sealed record ListContactEnquiryAssigneesQuery : IRequest<Result<IReadOnlyList<ContactEnquiryAssignee>>>;

public sealed record ExportContactEnquiriesQuery(string? Search, string? Status, string? EnquiryType, DateOnly? From, DateOnly? To, string? Sort) : IRequest<Result<ContactEnquiryExport>>;

public sealed class ListContactEnquiriesValidator : AbstractValidator<ListContactEnquiriesQuery>
{
    public ListContactEnquiriesValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Search).MaximumLength(120);
        RuleFor(query => query.To).GreaterThanOrEqualTo(query => query.From).When(query => query.From is not null && query.To is not null).WithMessage("The end date must be on or after the start date.");
    }
}

public sealed class ContactEnquiryAdminQueryHandler :
    IRequestHandler<ListContactEnquiriesQuery, Result<ContactEnquiryList>>,
    IRequestHandler<GetContactEnquiryQuery, Result<ContactEnquiryDetail>>,
    IRequestHandler<ListContactEnquiryAssigneesQuery, Result<IReadOnlyList<ContactEnquiryAssignee>>>,
    IRequestHandler<ExportContactEnquiriesQuery, Result<ContactEnquiryExport>>
{
    public const int ExportLimit = 5000;

    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly IContactEnquiryStore _store;

    public ContactEnquiryAdminQueryHandler(ICurrentActor actor, IRoleRepository roles, IPermissionService permissions, IContactEnquiryStore store)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _store = store;
    }

    public async Task<Result<ContactEnquiryList>> Handle(ListContactEnquiriesQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<ContactEnquiryList>(denied.Error);
        }

        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.PageSize, 1, 100);
        var filter = Filter(request.Search, request.Status, request.EnquiryType, request.From, request.To, request.Sort);
        var found = await _store.SearchAsync(filter, page, size, cancellationToken).ConfigureAwait(false);
        var summary = await _store.SummaryAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new ContactEnquiryList(found.Items, page, size, found.Total, summary));
    }

    public async Task<Result<ContactEnquiryDetail>> Handle(GetContactEnquiryQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<ContactEnquiryDetail>(denied.Error);
        }

        var enquiry = await _store.GetAsync(request.Id, cancellationToken).ConfigureAwait(false);
        var item = await _store.GetItemAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (enquiry is null || item is null)
        {
            return Result.Failure<ContactEnquiryDetail>(ContactEnquiryErrors.NotFound);
        }

        var notes = await _store.NotesAsync(enquiry.Id, cancellationToken).ConfigureAwait(false);
        var deliveries = await _store.DeliveriesAsync(enquiry.Id, cancellationToken).ConfigureAwait(false);
        return Result.Success(new ContactEnquiryDetail(item, enquiry.Message, enquiry.ResolvedAt, enquiry.UpdatedAt, notes, deliveries));
    }

    public async Task<Result<IReadOnlyList<ContactEnquiryAssignee>>> Handle(ListContactEnquiryAssigneesQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<IReadOnlyList<ContactEnquiryAssignee>>(denied.Error);
        }

        return Result.Success(await _store.AssigneesAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<ContactEnquiryExport>> Handle(ExportContactEnquiriesQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<ContactEnquiryExport>(denied.Error);
        }

        var filter = Filter(request.Search, request.Status, request.EnquiryType, request.From, request.To, request.Sort);
        var found = await _store.SearchAsync(filter, 1, ExportLimit, cancellationToken).ConfigureAwait(false);
        var csv = new StringBuilder();
        csv.AppendLine("Enquiry number,Submitted (UTC),Name,Email,Phone,Business,Enquiry type,Status,Email notification,Assigned to");
        foreach (var item in found.Items)
        {
            csv.AppendJoin(',', new[]
            {
                item.EnquiryNumber,
                item.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                item.FullName,
                item.Email,
                item.PhoneNumber,
                item.BusinessName ?? "",
                ContactEnquiryTypes.Label(item.EnquiryType),
                item.Status,
                item.EmailNotificationStatus,
                item.AssignedAdminName ?? "",
            }.Select(Cell)).AppendLine();
        }

        return Result.Success(new ContactEnquiryExport("contact-enquiries.csv", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray()));
    }

    public static string Cell(string value)
    {
        var safe = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' ? "'" + value : value;
        return safe.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{safe.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : safe;
    }

    public static ContactEnquiryFilter Filter(string? search, string? status, string? enquiryType, DateOnly? from, DateOnly? to, string? sort) => new(
        string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
        ContactEnquiryStatuses.IsKnown(status) ? status : null,
        ContactEnquiryTypes.IsKnown(enquiryType) ? enquiryType : null,
        from?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
        to?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
        string.Equals(sort, "oldest", StringComparison.OrdinalIgnoreCase));

    private Task<Result> GateAsync(CancellationToken cancellationToken) =>
        PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken);
}
