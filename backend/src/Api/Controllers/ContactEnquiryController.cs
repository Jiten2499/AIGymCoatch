using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.ContactEnquiries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LifeFitAI.Api.Controllers;

[AllowAnonymous]
[EnableRateLimiting("contact")]
public sealed class PublicContactEnquiryController : ApiControllerBase
{
    public PublicContactEnquiryController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpPost("public/contact-enquiries")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Submit(SubmitContactEnquiryBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SubmitContactEnquiryCommand(body.FullName, body.Email, body.PhoneNumber, body.BusinessName, body.EnquiryType, body.Message, body.PrivacyConsent, body.Website), cancellationToken)).ToActionResult();
}

[Authorize]
public sealed class ContactEnquiryAdminController : ApiControllerBase
{
    public ContactEnquiryAdminController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("platform/contact-enquiries")]
    public async Task<IActionResult> List(string? search, string? status, string? enquiryType, DateOnly? from, DateOnly? to, string? sort, int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListContactEnquiriesQuery(search, status, enquiryType, from, to, sort, page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("platform/contact-enquiries/export")]
    public async Task<IActionResult> Export(string? search, string? status, string? enquiryType, DateOnly? from, DateOnly? to, string? sort, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ExportContactEnquiriesQuery(search, status, enquiryType, from, to, sort), cancellationToken);
        return result.IsSuccess ? File(result.Value.Content, "text/csv; charset=utf-8", result.Value.FileName) : result.ToActionResult();
    }

    [HttpGet("platform/contact-enquiries/assignees")]
    public async Task<IActionResult> Assignees(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListContactEnquiryAssigneesQuery(), cancellationToken)).ToActionResult();

    [HttpGet("platform/contact-enquiries/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetContactEnquiryQuery(id), cancellationToken)).ToActionResult();

    [HttpPut("platform/contact-enquiries/{id:guid}/status")]
    public async Task<IActionResult> ChangeStatus(Guid id, ContactEnquiryStatusBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new ChangeContactEnquiryStatusCommand(id, body.Status), cancellationToken)).ToActionResult();

    [HttpPut("platform/contact-enquiries/{id:guid}/assignee")]
    public async Task<IActionResult> Assign(Guid id, ContactEnquiryAssigneeBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new AssignContactEnquiryCommand(id, body.AdminUserId), cancellationToken)).ToActionResult();

    [HttpPost("platform/contact-enquiries/{id:guid}/notes")]
    public async Task<IActionResult> AddNote(Guid id, ContactEnquiryNoteBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new AddContactEnquiryNoteCommand(id, body.Body), cancellationToken)).ToActionResult();

    [HttpPost("platform/contact-enquiries/{id:guid}/resend-notification")]
    public async Task<IActionResult> ResendNotification(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new ResendContactEnquiryNotificationCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("platform/contact-enquiry-settings")]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetContactEnquirySettingsQuery(), cancellationToken)).ToActionResult();

    [HttpPut("platform/contact-enquiry-settings")]
    public async Task<IActionResult> UpdateSettings(ContactEnquirySettingsBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new UpdateContactEnquirySettingsCommand(body.NotificationsEnabled, body.RecipientEmail, body.CcRecipients, body.SubjectPrefix, body.AcknowledgementEnabled, body.AcknowledgementSubject, body.AcknowledgementBody), cancellationToken)).ToActionResult();

    [HttpPost("platform/contact-enquiry-settings/test-email")]
    public async Task<IActionResult> TestEmail(CancellationToken cancellationToken) =>
        (await Sender.Send(new SendContactEnquiryTestEmailCommand(), cancellationToken)).ToActionResult();
}

public sealed class SubmitContactEnquiryBody
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public string? BusinessName { get; set; }
    public string EnquiryType { get; set; } = "";
    public string Message { get; set; } = "";
    public bool PrivacyConsent { get; set; }
    public string? Website { get; set; }
}

public sealed record ContactEnquiryStatusBody(string Status);

public sealed record ContactEnquiryAssigneeBody(Guid? AdminUserId);

public sealed record ContactEnquiryNoteBody(string Body);

public sealed class ContactEnquirySettingsBody
{
    public bool NotificationsEnabled { get; set; }
    public string? RecipientEmail { get; set; }
    public List<string>? CcRecipients { get; set; }
    public string SubjectPrefix { get; set; } = "";
    public bool AcknowledgementEnabled { get; set; }
    public string AcknowledgementSubject { get; set; } = "";
    public string AcknowledgementBody { get; set; } = "";
}
