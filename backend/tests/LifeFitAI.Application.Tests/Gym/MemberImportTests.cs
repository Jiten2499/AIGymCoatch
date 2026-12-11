using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Gym.Members;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Gym;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Gym;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Gym;

public sealed class MemberImportTests
{
    private readonly DateTime _now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Template_ContainsRequiredHeadersAndSampleRow()
    {
        var spreadsheet = new ClosedXmlMemberImportSpreadsheet();
        var file = spreadsheet.CreateTemplate();

        file.FileName.Should().EndWith(".xlsx");
        file.Content.Length.Should().BeGreaterThan(0);

        using var stream = new MemoryStream(file.Content);
        var parsed = spreadsheet.Parse(stream);
        parsed.IsSuccess.Should().BeTrue();
        parsed.Value.Should().ContainSingle();
        parsed.Value[0].FirstName.Should().Be("Ada");
        parsed.Value[0].Email.Should().Be("ada@example.com");
    }

    [Fact]
    public async Task Import_CreatesMembersAndQueuesInvitations()
    {
        var spreadsheet = new ClosedXmlMemberImportSpreadsheet();
        var template = spreadsheet.CreateTemplate();
        using var stream = new MemoryStream(template.Content);
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<CreateMemberCommand>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var command = call.Arg<CreateMemberCommand>();
                command.SendActivationLink.Should().BeTrue();
                command.EnableBasicAppAccess.Should().BeTrue();
                command.Email.Should().NotBeNullOrWhiteSpace();
                return Result.Success(new MemberResponse(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "MIMPORT1",
                    command.Email,
                    command.FirstName,
                    command.LastName,
                    command.Phone,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    DateOnly.FromDateTime(_now),
                    ProfileStatus.Active,
                    null,
                    null,
                    null,
                    null,
                    false));
            });

        var result = await Handler(spreadsheet, sender).Handle(new ImportMembersCommand(stream), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Succeeded.Should().Be(1);
        result.Value.InvitationsQueued.Should().Be(1);
        await sender.Received(1).Send(Arg.Any<CreateMemberCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Import_EmptyWorkbook_Fails()
    {
        var spreadsheet = Substitute.For<IMemberImportSpreadsheet>();
        spreadsheet.Parse(Arg.Any<Stream>()).Returns(Result.Success<IReadOnlyList<MemberImportRow>>([]));
        using var stream = new MemoryStream([1, 2, 3]);

        var result = await Handler(spreadsheet, Substitute.For<ISender>()).Handle(new ImportMembersCommand(stream), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(GymErrors.ImportEmpty);
    }

    private ImportMembersCommandHandler Handler(IMemberImportSpreadsheet spreadsheet, ISender sender)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.TenantId.Returns(Guid.NewGuid());
        actor.UserId.Returns(Guid.NewGuid());
        var guard = Substitute.For<IOperationGuard>();
        guard.AllowAsync(PermissionCodes.MemberCreate, FeatureCodes.MemberManagement, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_now);
        return new ImportMembersCommandHandler(guard, actor, spreadsheet, sender, clock);
    }
}
