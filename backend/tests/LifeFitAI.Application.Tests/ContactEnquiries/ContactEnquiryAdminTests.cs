using FluentAssertions;
using LifeFitAI.Application.ContactEnquiries;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Application.Tests.ContactEnquiries;

public sealed class ContactEnquiryAdminTests
{
    [Fact]
    public async Task Non_super_admins_cannot_read_or_manage_enquiries()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        var id = await SubmitAsync(world, "owner@fit.test", "Fit Studio");

        (await world.Queries(false).Handle(new ListContactEnquiriesQuery(null, null, null, null, null, null, 1, 20), CancellationToken.None)).Error.Should().Be(IdentityErrors.Forbidden);
        (await world.Queries(false).Handle(new GetContactEnquiryQuery(id), CancellationToken.None)).Error.Should().Be(IdentityErrors.Forbidden);
        (await world.Queries(false).Handle(new ExportContactEnquiriesQuery(null, null, null, null, null, null), CancellationToken.None)).Error.Should().Be(IdentityErrors.Forbidden);
        (await world.Commands(false).Handle(new ChangeContactEnquiryStatusCommand(id, ContactEnquiryStatuses.Resolved), CancellationToken.None)).Error.Should().Be(IdentityErrors.Forbidden);
        (await world.Commands(false).Handle(new AddContactEnquiryNoteCommand(id, "note"), CancellationToken.None)).Error.Should().Be(IdentityErrors.Forbidden);
        (await world.Settings(false).Handle(new GetContactEnquirySettingsQuery(), CancellationToken.None)).Error.Should().Be(IdentityErrors.Forbidden);
        (await world.Db.Set<ContactEnquiry>().SingleAsync()).Status.Should().Be(ContactEnquiryStatuses.New);
    }

    [Fact]
    public async Task List_supports_search_filters_sorting_and_paging()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        var first = await SubmitAsync(world, "alpha@gym.test", "Alpha Gym");
        await SubmitAsync(world, "beta@gym.test", "Beta Fitness");
        await SubmitAsync(world, "gamma@gym.test", null);
        await world.Commands().Handle(new ChangeContactEnquiryStatusCommand(first, ContactEnquiryStatuses.InProgress), CancellationToken.None);
        var queries = world.Queries();

        var all = (await queries.Handle(new ListContactEnquiriesQuery(null, null, null, null, null, null, 1, 2), CancellationToken.None)).Value;
        all.TotalCount.Should().Be(3);
        all.Items.Should().HaveCount(2);
        all.Summary.Should().Be(new ContactEnquirySummary(3, 2, 1, 0, 0));
        (await queries.Handle(new ListContactEnquiriesQuery(null, null, null, null, null, null, 2, 2), CancellationToken.None)).Value.Items.Should().HaveCount(1);
        (await queries.Handle(new ListContactEnquiriesQuery("beta fit", null, null, null, null, null, 1, 20), CancellationToken.None)).Value.Items.Should().ContainSingle(item => item.Email == "beta@gym.test");
        (await queries.Handle(new ListContactEnquiriesQuery("GAMMA@", null, null, null, null, null, 1, 20), CancellationToken.None)).Value.Items.Should().ContainSingle();
        var number = (await world.Db.Set<ContactEnquiry>().SingleAsync(item => item.Id == first)).EnquiryNumber;
        (await queries.Handle(new ListContactEnquiriesQuery(number.ToLowerInvariant(), null, null, null, null, null, 1, 20), CancellationToken.None)).Value.Items.Should().ContainSingle(item => item.Id == first);
        (await queries.Handle(new ListContactEnquiriesQuery(null, ContactEnquiryStatuses.InProgress, null, null, null, null, 1, 20), CancellationToken.None)).Value.Items.Should().ContainSingle(item => item.Id == first);
        (await queries.Handle(new ListContactEnquiriesQuery(null, null, ContactEnquiryTypes.Partnership, null, null, null, 1, 20), CancellationToken.None)).Value.TotalCount.Should().Be(0);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        (await queries.Handle(new ListContactEnquiriesQuery(null, null, null, today, today, null, 1, 20), CancellationToken.None)).Value.TotalCount.Should().Be(3);
        (await queries.Handle(new ListContactEnquiriesQuery(null, null, null, today.AddDays(1), null, null, 1, 20), CancellationToken.None)).Value.TotalCount.Should().Be(0);
        var oldest = (await queries.Handle(new ListContactEnquiriesQuery(null, null, null, null, null, "oldest", 1, 20), CancellationToken.None)).Value.Items;
        var newest = (await queries.Handle(new ListContactEnquiriesQuery(null, null, null, null, null, "newest", 1, 20), CancellationToken.None)).Value.Items;
        oldest.Select(item => item.Id).Should().Equal(newest.Select(item => item.Id).Reverse());
        new ListContactEnquiriesValidator().Validate(new ListContactEnquiriesQuery(null, null, null, null, null, null, 1, 500)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Status_notes_and_assignment_are_recorded()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        var id = await SubmitAsync(world, "owner@fit.test", "Fit Studio");
        var commands = world.Commands();

        (await commands.Handle(new ChangeContactEnquiryStatusCommand(id, ContactEnquiryStatuses.Resolved), CancellationToken.None)).IsSuccess.Should().BeTrue();
        (await commands.Handle(new AddContactEnquiryNoteCommand(id, "Called the owner, demo booked."), CancellationToken.None)).IsSuccess.Should().BeTrue();
        (await commands.Handle(new AssignContactEnquiryCommand(id, ContactEnquiryWorld.AdminId), CancellationToken.None)).IsSuccess.Should().BeTrue();
        (await commands.Handle(new ChangeContactEnquiryStatusCommand(id, "Archived"), CancellationToken.None)).Error.Should().Be(ContactEnquiryErrors.StatusInvalid);
        (await commands.Handle(new ChangeContactEnquiryStatusCommand(Guid.NewGuid(), ContactEnquiryStatuses.Closed), CancellationToken.None)).Error.Should().Be(ContactEnquiryErrors.NotFound);

        var detail = (await world.Queries().Handle(new GetContactEnquiryQuery(id), CancellationToken.None)).Value;
        detail.Enquiry.Status.Should().Be(ContactEnquiryStatuses.Resolved);
        detail.ResolvedAt.Should().NotBeNull();
        detail.Enquiry.AssignedAdminName.Should().Be("Asha Admin");
        detail.Notes.Should().ContainSingle(note => note.Body == "Called the owner, demo booked." && note.AuthorName == "Asha Admin");
        (await world.Db.AuditLogs.CountAsync(log => log.Entity == "ContactEnquiry" && log.EntityId == id)).Should().Be(3);

        await commands.Handle(new ChangeContactEnquiryStatusCommand(id, ContactEnquiryStatuses.InProgress), CancellationToken.None);
        (await world.Db.Set<ContactEnquiry>().SingleAsync()).ResolvedAt.Should().BeNull();
    }

    [Fact]
    public async Task Assignment_rejects_users_who_are_not_super_admins()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        var id = await SubmitAsync(world, "owner@fit.test", null);

        var result = await world.Commands(assigneeIsSuperAdmin: false).Handle(new AssignContactEnquiryCommand(id, Guid.NewGuid()), CancellationToken.None);

        result.Error.Should().Be(ContactEnquiryErrors.AssigneeInvalid);
    }

    [Fact]
    public async Task Settings_validate_recipients_and_drive_new_notifications()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        var validator = new UpdateContactEnquirySettingsValidator();
        validator.Validate(Settings(true, null, [])).IsValid.Should().BeFalse();
        validator.Validate(Settings(true, "not-an-email", [])).IsValid.Should().BeFalse();
        validator.Validate(Settings(true, "team@growventur.test", ["bad"])).IsValid.Should().BeFalse();
        validator.Validate(Settings(false, null, [])).IsValid.Should().BeTrue();

        var saved = await world.Settings().Handle(Settings(true, "Team@Growventur.test", ["cc@growventur.test", "CC@growventur.test"]), CancellationToken.None);
        saved.Value.RecipientEmail.Should().Be("team@growventur.test");
        saved.Value.CcRecipients.Should().Equal("cc@growventur.test");

        await SubmitAsync(world, "owner@fit.test", null);
        world.Sent.Select(item => item.Recipient).Should().Equal("team@growventur.test", "cc@growventur.test");

        world.Sent.Clear();
        var test = await world.Settings().Handle(new SendContactEnquiryTestEmailCommand(), CancellationToken.None);
        test.Value.Recipients.Should().Equal("team@growventur.test", "cc@growventur.test");
        world.Sent.Should().OnlyContain(item => item.Classification == "Test");
    }

    [Fact]
    public async Task Test_email_requires_a_recipient()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();

        var result = await world.Settings().Handle(new SendContactEnquiryTestEmailCommand(), CancellationToken.None);

        result.Error.Should().Be(ContactEnquiryErrors.RecipientRequired);
        world.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Export_escapes_cells_against_spreadsheet_formulas()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        await SubmitAsync(world, "owner@fit.test", "=HYPERLINK(\"x\")");

        var export = (await world.Queries().Handle(new ExportContactEnquiriesQuery(null, null, null, null, null, null), CancellationToken.None)).Value;
        var text = System.Text.Encoding.UTF8.GetString(export.Content);

        text.Should().Contain("\"'=HYPERLINK(\"\"x\"\")\"");
        ContactEnquiryAdminQueryHandler.Cell("+1").Should().Be("'+1");
        ContactEnquiryAdminQueryHandler.Cell("a,b").Should().Be("\"a,b\"");
    }

    private static UpdateContactEnquirySettingsCommand Settings(bool enabled, string? recipient, string[] cc) =>
        new(enabled, recipient, cc, "[Growventur Enquiry]", false, "We received your enquiry", ContactEnquirySetting.DefaultAcknowledgementBody);

    private static async Task<Guid> SubmitAsync(ContactEnquiryWorld world, string email, string? business)
    {
        var receipt = await world.Submitter().Handle(ContactEnquiryWorld.Valid(email) with { BusinessName = business }, CancellationToken.None);
        return (await world.Db.Set<ContactEnquiry>().SingleAsync(item => item.EnquiryNumber == receipt.Value.EnquiryNumber)).Id;
    }
}
