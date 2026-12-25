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

public sealed record ContactEnquirySettingsView(
    bool NotificationsEnabled,
    string? RecipientEmail,
    IReadOnlyList<string> CcRecipients,
    string SubjectPrefix,
    bool AcknowledgementEnabled,
    string AcknowledgementSubject,
    string AcknowledgementBody,
    bool EmailDeliveryConfigured,
    DateTime? UpdatedAt);

public sealed record ContactEnquiryTestResult(IReadOnlyList<string> Recipients);

public sealed record GetContactEnquirySettingsQuery : IRequest<Result<ContactEnquirySettingsView>>;

public sealed record UpdateContactEnquirySettingsCommand(
    bool NotificationsEnabled,
    string? RecipientEmail,
    IReadOnlyList<string>? CcRecipients,
    string SubjectPrefix,
    bool AcknowledgementEnabled,
    string AcknowledgementSubject,
    string AcknowledgementBody) : IRequest<Result<ContactEnquirySettingsView>>;

public sealed record SendContactEnquiryTestEmailCommand : IRequest<Result<ContactEnquiryTestResult>>;

public sealed class UpdateContactEnquirySettingsValidator : AbstractValidator<UpdateContactEnquirySettingsCommand>
{
    public const int MaxCcRecipients = 10;

    public UpdateContactEnquirySettingsValidator()
    {
        RuleFor(command => command.RecipientEmail)
            .Must(value => string.IsNullOrWhiteSpace(value) || ContactInput.IsEmail(value)).WithMessage("Enter a valid primary recipient email.");
        RuleFor(command => command.RecipientEmail)
            .NotEmpty().When(command => command.NotificationsEnabled).WithMessage("Enter a primary recipient email to turn on notifications.");
        RuleFor(command => command.CcRecipients)
            .Must(list => list is null || list.Count <= MaxCcRecipients).WithMessage($"Add at most {MaxCcRecipients} CC recipients.");
        RuleForEach(command => command.CcRecipients)
            .Must(ContactInput.IsEmail).WithMessage("Each CC recipient must be a valid email address.");
        RuleFor(command => command.SubjectPrefix)
            .Must(value => ContactInput.Clean(value).Length is >= 1 and <= 80 && !value.Contains('\n')).WithMessage("Enter a subject prefix up to 80 characters.");
        RuleFor(command => command.AcknowledgementSubject)
            .Must(value => ContactInput.Clean(value).Length is >= 1 and <= 200 && !value.Contains('\n')).WithMessage("Enter an acknowledgement subject up to 200 characters.");
        RuleFor(command => command.AcknowledgementBody)
            .Must(value => ContactInput.Clean(value).Length is >= 1 and <= 4000).WithMessage("Enter an acknowledgement message up to 4000 characters.");
    }
}

public sealed class ContactEnquirySettingsHandler :
    IRequestHandler<GetContactEnquirySettingsQuery, Result<ContactEnquirySettingsView>>,
    IRequestHandler<UpdateContactEnquirySettingsCommand, Result<ContactEnquirySettingsView>>,
    IRequestHandler<SendContactEnquiryTestEmailCommand, Result<ContactEnquiryTestResult>>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly IContactEnquiryStore _store;
    private readonly IEmailConfigCache _emailConfiguration;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;
    private readonly ContactEnquiryMailer _mailer;

    public ContactEnquirySettingsHandler(
        ICurrentActor actor,
        IRoleRepository roles,
        IPermissionService permissions,
        IContactEnquiryStore store,
        IEmailConfigCache emailConfiguration,
        IAuditLogRepository audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IClientContext client,
        IEmailService email,
        IEmailTemplateRenderer templates,
        IPublicAppLinks links,
        ILogger<ContactEnquirySettingsHandler> logger)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _store = store;
        _emailConfiguration = emailConfiguration;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
        _mailer = new ContactEnquiryMailer(email, templates, links, logger);
    }

    public async Task<Result<ContactEnquirySettingsView>> Handle(GetContactEnquirySettingsQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<ContactEnquirySettingsView>(denied.Error);
        }

        var setting = await _store.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(await ViewAsync(setting ?? ContactEnquirySetting.CreateDefault(_clock.UtcNow), setting is not null, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<ContactEnquirySettingsView>> Handle(UpdateContactEnquirySettingsCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<ContactEnquirySettingsView>(denied.Error);
        }

        var setting = await _store.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
        if (setting is null)
        {
            setting = ContactEnquirySetting.CreateDefault(_clock.UtcNow);
            await _store.AddSettingsAsync(setting, cancellationToken).ConfigureAwait(false);
        }

        var cc = (request.CcRecipients ?? [])
            .Select(value => value.Trim().ToLowerInvariant())
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        setting.Update(
            request.NotificationsEnabled,
            request.RecipientEmail,
            cc,
            ContactInput.Clean(request.SubjectPrefix),
            request.AcknowledgementEnabled,
            ContactInput.Clean(request.AcknowledgementSubject),
            ContactInput.Clean(request.AcknowledgementBody),
            _clock.UtcNow);
        var summary = $"notifications={setting.NotificationsEnabled};cc={cc.Length};acknowledgement={setting.AcknowledgementEnabled}";
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), null, _actor.UserId, "ContactEnquirySettingsUpdated", "ContactEnquirySettings", null, null, summary, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(await ViewAsync(setting, true, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<ContactEnquiryTestResult>> Handle(SendContactEnquiryTestEmailCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<ContactEnquiryTestResult>(denied.Error);
        }

        var setting = await _store.GetSettingsAsync(cancellationToken).ConfigureAwait(false) ?? ContactEnquirySetting.CreateDefault(_clock.UtcNow);
        var queued = await _mailer.QueueTestAsync(setting, _clock.UtcNow, cancellationToken).ConfigureAwait(false);
        if (queued.IsFailure)
        {
            return Result.Failure<ContactEnquiryTestResult>(queued.Error);
        }

        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), null, _actor.UserId, "ContactEnquiryTestEmailQueued", "ContactEnquirySettings", null, null, queued.Value.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new ContactEnquiryTestResult(queued.Value));
    }

    private async Task<ContactEnquirySettingsView> ViewAsync(ContactEnquirySetting setting, bool saved, CancellationToken cancellationToken)
    {
        var email = await _emailConfiguration.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        return new ContactEnquirySettingsView(
            setting.NotificationsEnabled,
            setting.RecipientEmail,
            setting.CcList(),
            setting.SubjectPrefix,
            setting.AcknowledgementEnabled,
            setting.AcknowledgementSubject,
            setting.AcknowledgementBody,
            email is { IsEnabled: true },
            saved ? setting.UpdatedAt : null);
    }

    private Task<Result> GateAsync(CancellationToken cancellationToken) =>
        PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken);
}
