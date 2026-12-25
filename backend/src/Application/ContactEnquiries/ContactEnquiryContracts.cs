using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.ContactEnquiries;

public static class ContactEnquiryErrors
{
    public static readonly Error NotFound = new("contact.not_found", "The enquiry was not found.");

    public static readonly Error StatusInvalid = new("contact.status_invalid", "Choose New, In Progress, Resolved, or Closed.");

    public static readonly Error AssigneeInvalid = new("contact.assignee_invalid", "Assign the enquiry to an active Super Admin.");

    public static readonly Error RecipientRequired = new("contact.recipient_required", "Save a primary notification recipient before sending a test email.");
}

public sealed record ContactEnquiryReceipt(string EnquiryNumber);

public sealed record ContactEnquiryFilter(string? Search, string? Status, string? EnquiryType, DateTime? FromUtc, DateTime? ToUtc, bool OldestFirst);

public sealed record ContactEnquiryListItem(
    Guid Id,
    string EnquiryNumber,
    string FullName,
    string Email,
    string PhoneNumber,
    string? BusinessName,
    string EnquiryType,
    string Status,
    string EmailNotificationStatus,
    DateTime? EmailSentAt,
    Guid? AssignedAdminUserId,
    string? AssignedAdminName,
    DateTime CreatedAt);

public sealed record ContactEnquirySummary(int Total, int New, int InProgress, int Resolved, int Closed);

public sealed record ContactEnquiryList(IReadOnlyList<ContactEnquiryListItem> Items, int Page, int PageSize, int TotalCount, ContactEnquirySummary Summary);

public sealed record ContactEnquiryNoteView(Guid Id, string Body, Guid AuthorUserId, string AuthorName, DateTime CreatedAt);

public sealed record ContactEnquiryDeliveryView(Guid Id, string Recipient, string TemplateKey, string Status, int AttemptCount, string? FailureReason, DateTime QueuedAt, DateTime? SentAt);

public sealed record ContactEnquiryDetail(
    ContactEnquiryListItem Enquiry,
    string Message,
    DateTime? ResolvedAt,
    DateTime UpdatedAt,
    IReadOnlyList<ContactEnquiryNoteView> Notes,
    IReadOnlyList<ContactEnquiryDeliveryView> Deliveries);

public sealed record ContactEnquiryAssignee(Guid UserId, string Name, string Email);

public sealed record ContactEnquiryExport(string FileName, byte[] Content);

public interface IContactEnquiryStore
{
    Task AddAsync(ContactEnquiry enquiry, CancellationToken cancellationToken);

    Task<ContactEnquiry?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<ContactEnquiry?> FindDuplicateAsync(string submissionHash, DateTime sinceUtc, CancellationToken cancellationToken);

    Task<(IReadOnlyList<ContactEnquiryListItem> Items, int Total)> SearchAsync(ContactEnquiryFilter filter, int page, int pageSize, CancellationToken cancellationToken);

    Task<ContactEnquirySummary> SummaryAsync(CancellationToken cancellationToken);

    Task<ContactEnquiryListItem?> GetItemAsync(Guid id, CancellationToken cancellationToken);

    Task AddNoteAsync(ContactEnquiryNote note, CancellationToken cancellationToken);

    Task<IReadOnlyList<ContactEnquiryNoteView>> NotesAsync(Guid enquiryId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ContactEnquiryDeliveryView>> DeliveriesAsync(Guid enquiryId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ContactEnquiryAssignee>> AssigneesAsync(CancellationToken cancellationToken);

    Task<ContactEnquirySetting?> GetSettingsAsync(CancellationToken cancellationToken);

    Task AddSettingsAsync(ContactEnquirySetting setting, CancellationToken cancellationToken);
}

public static partial class ContactInput
{
    public const int MessageMinLength = 10;

    public const int MessageMaxLength = 4000;

    public const int MaxLinks = 3;

    public static readonly TimeSpan DuplicateWindow = TimeSpan.FromMinutes(10);

    public static string Clean(string? value) =>
        new string((value ?? string.Empty).Where(character => !char.IsControl(character) || character is '\n' or '\t').ToArray())
            .Replace("\r", string.Empty, StringComparison.Ordinal)
            .Trim();

    public static string NormalizePhone(string? value)
    {
        var digits = PhoneSeparators().Replace(value ?? string.Empty, string.Empty);
        return digits.StartsWith("00", StringComparison.Ordinal) ? "+" + digits[2..] : digits;
    }

    public static bool IsPhone(string? value) => PhonePattern().IsMatch(NormalizePhone(value));

    public static bool IsEmail(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 320 && EmailPattern().IsMatch(value.Trim());

    public static bool HasMarkup(string? value) => !string.IsNullOrEmpty(value) && (value.Contains('<') || value.Contains('>'));

    public static int LinkCount(string? value) => string.IsNullOrEmpty(value) ? 0 : LinkPattern().Matches(value).Count;

    public static string Hash(string email, string enquiryType, string message)
    {
        var normalized = $"{email.Trim().ToLowerInvariant()}|{enquiryType}|{Whitespace().Replace(message.Trim().ToLowerInvariant(), " ")}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    public static string NewEnquiryNumber(DateTime utcNow)
    {
        const string alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
        var suffix = string.Create(6, alphabet, (span, chars) =>
        {
            for (var index = 0; index < span.Length; index++)
            {
                span[index] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
            }
        });
        return $"ENQ-{utcNow:yyMMdd}-{suffix}";
    }

    [GeneratedRegex(@"[\s\-().]")]
    private static partial Regex PhoneSeparators();

    [GeneratedRegex(@"^\+[1-9]\d{7,14}$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^[^@\s<>]+@[^@\s<>]+\.[^@\s<>]{2,}$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"https?://|www\.", RegexOptions.IgnoreCase)]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
