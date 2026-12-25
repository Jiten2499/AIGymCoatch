using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Application.ContactEnquiries;

public sealed record ChangeContactEnquiryStatusCommand(Guid Id, string Status) : IRequest<Result>;

public sealed record AssignContactEnquiryCommand(Guid Id, Guid? AdminUserId) : IRequest<Result>;

public sealed record AddContactEnquiryNoteCommand(Guid Id, string Body) : IRequest<Result>;

public sealed record ResendContactEnquiryNotificationCommand(Guid Id) : IRequest<Result>;

public sealed class ChangeContactEnquiryStatusValidator : AbstractValidator<ChangeContactEnquiryStatusCommand>
{
    public ChangeContactEnquiryStatusValidator() =>
        RuleFor(command => command.Status).Must(ContactEnquiryStatuses.IsKnown).WithMessage(ContactEnquiryErrors.StatusInvalid.Description);
}

public sealed class AddContactEnquiryNoteValidator : AbstractValidator<AddContactEnquiryNoteCommand>
{
    public AddContactEnquiryNoteValidator() =>
        RuleFor(command => command.Body).Must(body => ContactInput.Clean(body).Length is >= 1 and <= 2000).WithMessage("Write a note between 1 and 2000 characters.");
}

public sealed class ContactEnquiryAdminCommandHandler :
    IRequestHandler<ChangeContactEnquiryStatusCommand, Result>,
    IRequestHandler<AssignContactEnquiryCommand, Result>,
    IRequestHandler<AddContactEnquiryNoteCommand, Result>,
    IRequestHandler<ResendContactEnquiryNotificationCommand, Result>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly IContactEnquiryStore _store;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;
    private readonly ContactEnquiryMailer _mailer;

    public ContactEnquiryAdminCommandHandler(
        ICurrentActor actor,
        IRoleRepository roles,
        IPermissionService permissions,
        IContactEnquiryStore store,
        IAuditLogRepository audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IClientContext client,
        IEmailService email,
        IEmailTemplateRenderer templates,
        IPublicAppLinks links,
        ILogger<ContactEnquiryAdminCommandHandler> logger)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _store = store;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
        _mailer = new ContactEnquiryMailer(email, templates, links, logger);
    }

    public async Task<Result> Handle(ChangeContactEnquiryStatusCommand request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (loaded.IsFailure)
        {
            return loaded;
        }

        if (!ContactEnquiryStatuses.IsKnown(request.Status))
        {
            return Result.Failure(ContactEnquiryErrors.StatusInvalid);
        }

        var enquiry = loaded.Value;
        var previous = enquiry.Status;
        enquiry.ChangeStatus(request.Status, _clock.UtcNow);
        return await SaveAsync("ContactEnquiryStatusChanged", enquiry.Id, previous, request.Status, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> Handle(AssignContactEnquiryCommand request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (loaded.IsFailure)
        {
            return loaded;
        }

        if (request.AdminUserId is Guid adminUserId && !await IsSuperAdminAsync(adminUserId, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(ContactEnquiryErrors.AssigneeInvalid);
        }

        var enquiry = loaded.Value;
        var previous = enquiry.AssignedAdminUserId;
        enquiry.Assign(request.AdminUserId);
        return await SaveAsync("ContactEnquiryAssigned", enquiry.Id, previous?.ToString(), request.AdminUserId?.ToString(), cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> Handle(AddContactEnquiryNoteCommand request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (loaded.IsFailure)
        {
            return loaded;
        }

        var note = ContactEnquiryNote.Create(Guid.NewGuid(), loaded.Value.Id, _actor.UserId!.Value, ContactInput.Clean(request.Body));
        await _store.AddNoteAsync(note, cancellationToken).ConfigureAwait(false);
        return await SaveAsync("ContactEnquiryNoteAdded", loaded.Value.Id, null, note.Id.ToString(), cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> Handle(ResendContactEnquiryNotificationCommand request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (loaded.IsFailure)
        {
            return loaded;
        }

        var enquiry = loaded.Value;
        var settings = await _store.GetSettingsAsync(cancellationToken).ConfigureAwait(false) ?? ContactEnquirySetting.CreateDefault(_clock.UtcNow);
        var outcome = await _mailer.QueueNotificationAsync(enquiry, settings, $":{_clock.UtcNow.Ticks}", cancellationToken).ConfigureAwait(false);
        if (outcome.Status != ContactNotificationStatuses.Queued)
        {
            return Result.Failure(new Error("contact.notification_unavailable", outcome.Status == ContactNotificationStatuses.Disabled
                ? "Turn on enquiry notifications in Contact & Enquiries settings first."
                : "Configure the notification recipient and email delivery before resending."));
        }

        if (enquiry.EmailSentAt is null)
        {
            enquiry.RecordNotification(outcome.Status, outcome.DeliveryLogId);
        }

        return await SaveAsync("ContactEnquiryNotificationResent", enquiry.Id, null, outcome.DeliveryLogId?.ToString(), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ContactEnquiry>> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<ContactEnquiry>(denied.Error);
        }

        var enquiry = await _store.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return enquiry is null ? Result.Failure<ContactEnquiry>(ContactEnquiryErrors.NotFound) : Result.Success(enquiry);
    }

    private async Task<bool> IsSuperAdminAsync(Guid userId, CancellationToken cancellationToken)
    {
        var names = await _roles.GetRoleNamesAsync(userId, PlatformConstants.PlatformTenantId, cancellationToken).ConfigureAwait(false);
        return names.Contains(RoleNames.SuperAdmin, StringComparer.Ordinal)
            && await _permissions.HasPermissionAsync(userId, PlatformConstants.PlatformTenantId, PermissionCodes.PlatformAdmin, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> SaveAsync(string action, Guid enquiryId, string? oldValue, string? newValue, CancellationToken cancellationToken)
    {
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), null, _actor.UserId, action, "ContactEnquiry", enquiryId, oldValue, newValue, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
