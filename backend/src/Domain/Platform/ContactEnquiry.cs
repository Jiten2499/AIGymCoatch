using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Platform;

public static class ContactEnquiryStatuses
{
    public const string New = "New";
    public const string InProgress = "InProgress";
    public const string Resolved = "Resolved";
    public const string Closed = "Closed";

    public static readonly string[] All = [New, InProgress, Resolved, Closed];

    public static bool IsKnown(string? value) => All.Contains(value, StringComparer.Ordinal);
}

public static class ContactEnquiryTypes
{
    public const string General = "General";
    public const string ProductDemo = "ProductDemo";
    public const string Pricing = "Pricing";
    public const string Onboarding = "Onboarding";
    public const string TechnicalSupport = "TechnicalSupport";
    public const string Partnership = "Partnership";
    public const string Other = "Other";

    public static readonly string[] All = [General, ProductDemo, Pricing, Onboarding, TechnicalSupport, Partnership, Other];

    public static bool IsKnown(string? value) => All.Contains(value, StringComparer.Ordinal);

    public static string Label(string value) => value switch
    {
        General => "General enquiry",
        ProductDemo => "Product demonstration",
        Pricing => "Pricing and subscription",
        Onboarding => "Gym onboarding",
        TechnicalSupport => "Technical support",
        Partnership => "Partnership",
        _ => "Other",
    };
}

public static class ContactNotificationStatuses
{
    public const string Queued = "Queued";
    public const string Sent = "Sent";
    public const string Disabled = "Disabled";
    public const string NotConfigured = "NotConfigured";
    public const string Failed = "Failed";
}

public sealed class ContactEnquiry : BaseEntity
{
    private ContactEnquiry()
    {
    }

    public string EnquiryNumber { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string PhoneNumber { get; private set; } = string.Empty;

    public string? BusinessName { get; private set; }

    public string EnquiryType { get; private set; } = ContactEnquiryTypes.General;

    public string Message { get; private set; } = string.Empty;

    public string Status { get; private set; } = ContactEnquiryStatuses.New;

    public Guid? AssignedAdminUserId { get; private set; }

    public string EmailNotificationStatus { get; private set; } = ContactNotificationStatuses.Disabled;

    public Guid? NotificationDeliveryLogId { get; private set; }

    public DateTime? EmailSentAt { get; private set; }

    public string SubmissionHash { get; private set; } = string.Empty;

    public DateTime? ResolvedAt { get; private set; }

    public static ContactEnquiry Submit(
        Guid id,
        string enquiryNumber,
        string fullName,
        string email,
        string phoneNumber,
        string? businessName,
        string enquiryType,
        string message,
        string submissionHash) =>
        new()
        {
            Id = id,
            EnquiryNumber = enquiryNumber,
            FullName = fullName,
            Email = email,
            PhoneNumber = phoneNumber,
            BusinessName = businessName,
            EnquiryType = enquiryType,
            Message = message,
            SubmissionHash = submissionHash,
            Status = ContactEnquiryStatuses.New,
        };

    public void RecordNotification(string status, Guid? deliveryLogId)
    {
        EmailNotificationStatus = status;
        NotificationDeliveryLogId = deliveryLogId;
    }

    public void MarkNotificationSent(DateTime sentAt)
    {
        EmailNotificationStatus = ContactNotificationStatuses.Sent;
        EmailSentAt ??= sentAt;
    }

    public void MarkNotificationFailed()
    {
        if (EmailSentAt is null)
        {
            EmailNotificationStatus = ContactNotificationStatuses.Failed;
        }
    }

    public void ChangeStatus(string status, DateTime utcNow)
    {
        Status = status;
        ResolvedAt = status is ContactEnquiryStatuses.Resolved or ContactEnquiryStatuses.Closed
            ? ResolvedAt ?? utcNow
            : null;
    }

    public void Assign(Guid? adminUserId) => AssignedAdminUserId = adminUserId;
}

public sealed class ContactEnquiryNote : BaseEntity
{
    private ContactEnquiryNote()
    {
    }

    public Guid ContactEnquiryId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public static ContactEnquiryNote Create(Guid id, Guid contactEnquiryId, Guid authorUserId, string body) =>
        new() { Id = id, ContactEnquiryId = contactEnquiryId, AuthorUserId = authorUserId, Body = body };
}

public sealed class ContactEnquirySetting
{
    public const int SingletonId = 1;

    public const string DefaultSubjectPrefix = "[Growventur Enquiry]";

    public const string DefaultAcknowledgementSubject = "We received your enquiry";

    public const string DefaultAcknowledgementBody =
        "Hello {name},\n\nThank you for contacting Growventur. We have received your enquiry ({enquiryNumber}) and our team will get back to you as soon as possible.\n\nThe Growventur team";

    private ContactEnquirySetting()
    {
    }

    public int Id { get; private set; }

    public bool NotificationsEnabled { get; private set; }

    public string? RecipientEmail { get; private set; }

    public string? CcRecipients { get; private set; }

    public string SubjectPrefix { get; private set; } = DefaultSubjectPrefix;

    public bool AcknowledgementEnabled { get; private set; }

    public string AcknowledgementSubject { get; private set; } = DefaultAcknowledgementSubject;

    public string AcknowledgementBody { get; private set; } = DefaultAcknowledgementBody;

    public DateTime UpdatedAt { get; private set; }

    public static ContactEnquirySetting CreateDefault(DateTime utcNow) => new() { Id = SingletonId, UpdatedAt = utcNow };

    public IReadOnlyList<string> CcList() =>
        string.IsNullOrWhiteSpace(CcRecipients)
            ? []
            : CcRecipients.Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void Update(
        bool notificationsEnabled,
        string? recipientEmail,
        IReadOnlyList<string> ccRecipients,
        string subjectPrefix,
        bool acknowledgementEnabled,
        string acknowledgementSubject,
        string acknowledgementBody,
        DateTime utcNow)
    {
        NotificationsEnabled = notificationsEnabled;
        RecipientEmail = string.IsNullOrWhiteSpace(recipientEmail) ? null : recipientEmail.Trim().ToLowerInvariant();
        CcRecipients = ccRecipients.Count == 0 ? null : string.Join(", ", ccRecipients);
        SubjectPrefix = subjectPrefix.Trim();
        AcknowledgementEnabled = acknowledgementEnabled;
        AcknowledgementSubject = acknowledgementSubject.Trim();
        AcknowledgementBody = acknowledgementBody.Trim();
        UpdatedAt = utcNow;
    }
}
