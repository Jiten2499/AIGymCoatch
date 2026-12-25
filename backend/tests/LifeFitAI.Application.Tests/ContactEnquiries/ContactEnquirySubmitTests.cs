using FluentAssertions;
using LifeFitAI.Application.ContactEnquiries;
using LifeFitAI.Application.Email;
using LifeFitAI.Domain.Email;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.Infrastructure.Email;
using LifeFitAI.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Application.Tests.ContactEnquiries;

public sealed class ContactEnquirySubmitTests
{
    [Fact]
    public async Task Submission_IsSaved_AndNotifiesTheConfiguredRecipients()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        await world.ConfigureAsync(true, "sales@growventur.test", ["ops@growventur.test"]);

        var result = await world.Submitter().Handle(ContactEnquiryWorld.Valid(message: "Please demo <b>Growventur</b> for our gyms."), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var saved = await world.Db.Set<ContactEnquiry>().SingleAsync();
        saved.EnquiryNumber.Should().Be(result.Value.EnquiryNumber).And.StartWith("ENQ-");
        saved.PhoneNumber.Should().Be("+919876543210");
        saved.Status.Should().Be(ContactEnquiryStatuses.New);
        saved.EmailNotificationStatus.Should().Be(ContactNotificationStatuses.Queued);
        saved.NotificationDeliveryLogId.Should().NotBeNull();
        world.Sent.Select(item => item.Recipient).Should().BeEquivalentTo(["sales@growventur.test", "ops@growventur.test"]);
        var notification = world.Sent[0];
        notification.TemplateKey.Should().Be(EmailTemplateKeys.ContactNotification);
        notification.Subject.Should().Contain("[Growventur Enquiry]").And.Contain(saved.EnquiryNumber).And.Contain("Product demonstration");
        notification.HtmlBody.Should().Contain($"https://growventur.test/admin/contact-enquiries/{saved.Id}");
        notification.HtmlBody.Should().Contain("&lt;b&gt;Growventur&lt;/b&gt;").And.NotContain("<b>Growventur</b>");
        notification.TenantId.Should().Be(PlatformConstants.PlatformTenantId);
        notification.IdempotencyKey.Should().StartWith(ContactEnquiryMailer.KeyPrefix(saved.Id));
    }

    [Fact]
    public async Task Disabled_notifications_still_save_the_enquiry()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        await world.ConfigureAsync(false, "sales@growventur.test");

        var result = await world.Submitter().Handle(ContactEnquiryWorld.Valid(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        (await world.Db.Set<ContactEnquiry>().SingleAsync()).EmailNotificationStatus.Should().Be(ContactNotificationStatuses.Disabled);
        world.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Missing_settings_save_the_enquiry_without_email()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();

        var result = await world.Submitter().Handle(ContactEnquiryWorld.Valid(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        world.Sent.Should().BeEmpty();
        (await world.Db.Set<ContactEnquiry>().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Email_failure_never_undoes_the_submission()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        await world.ConfigureAsync(true, "sales@growventur.test");
        world.Queue = _ => Result.Failure<Guid>(EmailErrors.Disabled);

        var notConfigured = await world.Submitter().Handle(ContactEnquiryWorld.Valid("one@fit.test"), CancellationToken.None);
        world.Queue = _ => throw new InvalidOperationException("SMTP offline");
        var failed = await world.Submitter().Handle(ContactEnquiryWorld.Valid("two@fit.test"), CancellationToken.None);

        notConfigured.IsSuccess.Should().BeTrue();
        failed.IsSuccess.Should().BeTrue();
        var saved = await world.Db.Set<ContactEnquiry>().OrderBy(item => item.Email).ToListAsync();
        saved.Select(item => item.EmailNotificationStatus).Should().Equal(ContactNotificationStatuses.NotConfigured, ContactNotificationStatuses.Failed);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public async Task Visitor_acknowledgement_follows_the_setting(bool acknowledgement, int expectedEmails)
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        await world.ConfigureAsync(true, "sales@growventur.test", acknowledgement: acknowledgement);

        var result = await world.Submitter().Handle(ContactEnquiryWorld.Valid(), CancellationToken.None);

        world.Sent.Should().HaveCount(expectedEmails);
        if (acknowledgement)
        {
            var ack = world.Sent.Single(item => item.TemplateKey == EmailTemplateKeys.ContactAcknowledgement);
            ack.Recipient.Should().Be("owner@fitstudio.test");
            ack.TextBody.Should().Contain("Ravi Kumar").And.Contain(result.Value.EnquiryNumber).And.NotContain("sales@growventur.test");
        }
    }

    [Fact]
    public async Task Duplicate_submission_returns_the_existing_enquiry()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        await world.ConfigureAsync(true, "sales@growventur.test");

        var first = await world.Submitter().Handle(ContactEnquiryWorld.Valid(), CancellationToken.None);
        var second = await world.Submitter().Handle(ContactEnquiryWorld.Valid(email: "OWNER@fitstudio.test", message: "We run three gyms and want a   demo of Growventur."), CancellationToken.None);

        second.Value.EnquiryNumber.Should().Be(first.Value.EnquiryNumber);
        (await world.Db.Set<ContactEnquiry>().CountAsync()).Should().Be(1);
        world.Sent.Should().HaveCount(1);
    }

    [Fact]
    public async Task Honeypot_submission_is_discarded_silently()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        await world.ConfigureAsync(true, "sales@growventur.test");

        var result = await world.Submitter().Handle(ContactEnquiryWorld.Valid() with { Website = "https://spam.test" }, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        (await world.Db.Set<ContactEnquiry>().CountAsync()).Should().Be(0);
        world.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Validator_requires_fields_and_rejects_bad_input()
    {
        var validator = new SubmitContactEnquiryValidator();

        validator.Validate(ContactEnquiryWorld.Valid()).IsValid.Should().BeTrue();
        var empty = validator.Validate(new SubmitContactEnquiryCommand("", "", "", null, "", "", false, null));
        empty.Errors.Select(error => error.PropertyName).Should().Contain(["FullName", "Email", "PhoneNumber", "EnquiryType", "Message", "PrivacyConsent"]);
        validator.Validate(ContactEnquiryWorld.Valid() with { Email = "not-an-email" }).IsValid.Should().BeFalse();
        validator.Validate(ContactEnquiryWorld.Valid() with { Email = "a@b" }).IsValid.Should().BeFalse();
        validator.Validate(ContactEnquiryWorld.Valid() with { PhoneNumber = "9876543210" }).IsValid.Should().BeFalse();
        validator.Validate(ContactEnquiryWorld.Valid() with { PhoneNumber = "+91 12" }).IsValid.Should().BeFalse();
        validator.Validate(ContactEnquiryWorld.Valid() with { PhoneNumber = "0044 20 7946 0958" }).IsValid.Should().BeTrue();
        validator.Validate(ContactEnquiryWorld.Valid() with { Message = "short" }).IsValid.Should().BeFalse();
        validator.Validate(ContactEnquiryWorld.Valid() with { Message = new string('a', 4001) }).IsValid.Should().BeFalse();
        validator.Validate(ContactEnquiryWorld.Valid() with { Message = "See http://a.test http://b.test http://c.test http://d.test now" }).IsValid.Should().BeFalse();
        validator.Validate(ContactEnquiryWorld.Valid() with { FullName = "<script>x</script>" }).IsValid.Should().BeFalse();
        validator.Validate(ContactEnquiryWorld.Valid() with { EnquiryType = "Sales" }).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Delivery_sync_records_sent_and_failed_notifications()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        await world.ConfigureAsync(true, "sales@growventur.test");
        var logId = Guid.NewGuid();
        world.Queue = _ => Result.Success(logId);
        await world.Submitter().Handle(ContactEnquiryWorld.Valid(), CancellationToken.None);
        var log = EmailDeliveryLog.Create(logId, PlatformConstants.PlatformTenantId, null, "sales@growventur.test", "s", EmailTemplateKeys.ContactNotification, "Smtp", EmailClassifications.Transactional, 3, "k", null, DateTime.UtcNow);

        log.MarkFailed("offline");
        await ContactEnquiryDeliverySync.ApplyAsync(world.Db, log, DateTime.UtcNow, CancellationToken.None);
        (await world.Db.Set<ContactEnquiry>().SingleAsync()).EmailNotificationStatus.Should().Be(ContactNotificationStatuses.Failed);

        log.MarkAccepted("provider-1", DateTime.UtcNow);
        await ContactEnquiryDeliverySync.ApplyAsync(world.Db, log, DateTime.UtcNow, CancellationToken.None);
        var saved = await world.Db.Set<ContactEnquiry>().SingleAsync();
        saved.EmailNotificationStatus.Should().Be(ContactNotificationStatuses.Sent);
        saved.EmailSentAt.Should().NotBeNull();
    }
}
