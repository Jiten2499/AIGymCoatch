using LifeFitAI.Application.Email;
using LifeFitAI.Domain.Email;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Results;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Application.ContactEnquiries;

public sealed record ContactNotificationOutcome(string Status, Guid? DeliveryLogId);

public sealed class ContactEnquiryMailer
{
    private readonly IEmailService _email;
    private readonly IEmailTemplateRenderer _templates;
    private readonly IPublicAppLinks _links;
    private readonly ILogger _logger;

    public ContactEnquiryMailer(IEmailService email, IEmailTemplateRenderer templates, IPublicAppLinks links, ILogger logger)
    {
        _email = email;
        _templates = templates;
        _links = links;
        _logger = logger;
    }

    public static string KeyPrefix(Guid enquiryId) => $"ContactEnquiry:{enquiryId:N}:";

    public async Task<ContactNotificationOutcome> QueueNotificationAsync(ContactEnquiry enquiry, ContactEnquirySetting settings, string? keySuffix, CancellationToken cancellationToken)
    {
        if (!settings.NotificationsEnabled)
        {
            return new(ContactNotificationStatuses.Disabled, null);
        }

        if (string.IsNullOrWhiteSpace(settings.RecipientEmail))
        {
            return new(ContactNotificationStatuses.NotConfigured, null);
        }

        var values = Values(enquiry, settings);
        var primary = await QueueAsync(settings.RecipientEmail, EmailTemplateKeys.ContactNotification, values, $"{KeyPrefix(enquiry.Id)}Notify:{settings.RecipientEmail}{keySuffix}", EmailClassifications.Transactional, cancellationToken).ConfigureAwait(false);
        foreach (var cc in settings.CcList())
        {
            await QueueAsync(cc, EmailTemplateKeys.ContactNotification, values, $"{KeyPrefix(enquiry.Id)}NotifyCc:{cc.ToLowerInvariant()}{keySuffix}", EmailClassifications.Transactional, cancellationToken).ConfigureAwait(false);
        }

        if (primary.IsSuccess)
        {
            return new(ContactNotificationStatuses.Queued, primary.Value);
        }

        return new(primary.Error.Code is "email.disabled" or "email.not_configured" ? ContactNotificationStatuses.NotConfigured : ContactNotificationStatuses.Failed, null);
    }

    public async Task QueueAcknowledgementAsync(ContactEnquiry enquiry, ContactEnquirySetting settings, CancellationToken cancellationToken)
    {
        if (!settings.AcknowledgementEnabled || !ContactInput.IsEmail(enquiry.Email))
        {
            return;
        }

        var values = new Dictionary<string, string>
        {
            ["name"] = enquiry.FullName,
            ["number"] = enquiry.EnquiryNumber,
            ["subject"] = settings.AcknowledgementSubject,
            ["body"] = settings.AcknowledgementBody,
        };
        await QueueAsync(enquiry.Email, EmailTemplateKeys.ContactAcknowledgement, values, $"{KeyPrefix(enquiry.Id)}Ack", EmailClassifications.Transactional, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<IReadOnlyList<string>>> QueueTestAsync(ContactEnquirySetting settings, DateTime utcNow, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.RecipientEmail))
        {
            return Result.Failure<IReadOnlyList<string>>(ContactEnquiryErrors.RecipientRequired);
        }

        var sample = ContactEnquiry.Submit(Guid.Empty, "ENQ-TEST", "Sample Visitor", "visitor@example.com", "+910000000000", "Sample Fitness Studio", ContactEnquiryTypes.ProductDemo, "This is a sample enquiry message used to test notification delivery.", string.Empty);
        var values = Values(sample, settings);
        values["link"] = _links.PageUrl("/admin/contact-enquiries");
        values["submittedAt"] = utcNow.ToString("u");
        var recipients = new[] { settings.RecipientEmail }.Concat(settings.CcList()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var recipient in recipients)
        {
            var queued = await QueueAsync(recipient, EmailTemplateKeys.ContactTest, values, $"ContactEnquiryTest:{recipient.ToLowerInvariant()}:{utcNow.Ticks}", EmailClassifications.Test, cancellationToken).ConfigureAwait(false);
            if (queued.IsFailure)
            {
                return Result.Failure<IReadOnlyList<string>>(queued.Error);
            }
        }

        return Result.Success<IReadOnlyList<string>>(recipients);
    }

    private Dictionary<string, string> Values(ContactEnquiry enquiry, ContactEnquirySetting settings) => new()
    {
        ["subjectPrefix"] = settings.SubjectPrefix,
        ["number"] = enquiry.EnquiryNumber,
        ["submittedAt"] = (enquiry.CreatedAt == default ? DateTime.UtcNow : enquiry.CreatedAt).ToString("u"),
        ["name"] = enquiry.FullName,
        ["email"] = enquiry.Email,
        ["phone"] = enquiry.PhoneNumber,
        ["business"] = enquiry.BusinessName ?? "",
        ["type"] = ContactEnquiryTypes.Label(enquiry.EnquiryType),
        ["message"] = enquiry.Message,
        ["link"] = _links.PageUrl($"/admin/contact-enquiries/{enquiry.Id}"),
    };

    private async Task<Result<Guid>> QueueAsync(string recipient, string templateKey, IReadOnlyDictionary<string, string> values, string idempotencyKey, string classification, CancellationToken cancellationToken)
    {
        try
        {
            var rendered = _templates.Render(templateKey, values);
            var queued = await _email.QueueAsync(
                new EmailMessageRequest(recipient, rendered.Subject, rendered.HtmlBody, rendered.TextBody, templateKey, PlatformConstants.PlatformTenantId, null, classification, idempotencyKey, null),
                cancellationToken).ConfigureAwait(false);
            if (queued.IsFailure)
            {
                _logger.LogWarning("Contact email {Template} was not queued: {Code}", templateKey, queued.Error.Code);
            }

            return queued;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Contact email {Template} could not be queued", templateKey);
            return Result.Failure<Guid>(new Error("email.queue_failed", "The email could not be queued."));
        }
    }
}
