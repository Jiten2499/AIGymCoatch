using FluentAssertions;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Identity.Profile;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Gym;
using LifeFitAI.Domain.Identity;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Identity;

public sealed class WorkspaceProfileTests
{
    private readonly Guid _tenantId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
    private readonly Guid _otherTenantId = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb2");
    private readonly Guid _userId = Guid.Parse("cccccccc-cccc-4ccc-8ccc-ccccccccccc1");

    [Fact]
    public async Task MemberProfile_SuppliesNameGenderAndBirthDateForTheCurrentTenant()
    {
        var user = UserAccount.Create(_userId, _tenantId, "ada@gym.test", "+15550001111", "hash", "salt", "Ada", "Account");
        var member = MemberProfile.Create(Guid.NewGuid(), _tenantId, _userId, "M1", new DateOnly(2026, 1, 1), "Ada", "Lovelace", "+15550002222");
        member.Update(new DateOnly(1992, 4, 12), "Female", null, null, "12 Lake Road", "Pune", "MH", "411001", ProfileStatus.Active, fitnessGoal: FitnessGoalType.Strength);
        var business = BusinessProfile.Create(Guid.NewGuid(), _tenantId, "UTC", "INR");
        business.Update(null, null, null, null, null, null, null, null, "India", null, null, "UTC", "INR");

        var people = Substitute.For<IPeopleRepository>();
        people.GetMemberByUserAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(member);
        people.GetStaffByUserAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns((StaffProfile?)null);
        var businesses = Substitute.For<IBusinessProfileRepository>();
        businesses.GetAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(business);

        var result = await Handler(user, people, businesses, _tenantId).Handle(new GetMyWorkspaceProfileQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.FirstName.Should().Be("Ada");
        result.Value.LastName.Should().Be("Lovelace");
        result.Value.Phone.Should().Be("+15550002222");
        result.Value.DateOfBirth.Should().Be(new DateOnly(1992, 4, 12));
        result.Value.Gender.Should().Be("Female");
        result.Value.Address.Should().Be("12 Lake Road");
        result.Value.City.Should().Be("Pune");
        result.Value.Country.Should().Be("India");
        result.Value.FitnessGoal.Should().Be("Strength");
        await people.Received(1).GetMemberByUserAsync(_tenantId, _userId, Arg.Any<CancellationToken>());
        await people.DidNotReceive().GetMemberByUserAsync(_otherTenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StaffProfile_SuppliesGenderAndBirthDateWhenNoMemberRecordExists()
    {
        var user = UserAccount.Create(_userId, _tenantId, "coach@gym.test", null, "hash", "salt", "Ravi", "Shah");
        var staff = StaffProfile.Create(Guid.NewGuid(), _tenantId, _userId, "T1", null, StaffType.Trainer, new DateOnly(2026, 1, 1));
        staff.SetPersonal(new DateOnly(1988, 9, 3), "Male", "Coach Street", null, null);

        var people = Substitute.For<IPeopleRepository>();
        people.GetMemberByUserAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns((MemberProfile?)null);
        people.GetStaffByUserAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(staff);

        var result = await Handler(user, people, Substitute.For<IBusinessProfileRepository>(), _tenantId)
            .Handle(new GetMyWorkspaceProfileQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.FirstName.Should().Be("Ravi");
        result.Value.LastName.Should().Be("Shah");
        result.Value.DateOfBirth.Should().Be(new DateOnly(1988, 9, 3));
        result.Value.Gender.Should().Be("Male");
        result.Value.Address.Should().Be("Coach Street");
    }

    [Fact]
    public async Task MissingWorkspaceRecords_FallBackToTheUserAccount()
    {
        var user = UserAccount.Create(_userId, _tenantId, "ada@gym.test", "+15550001111", "hash", "salt", "Ada", "Lovelace");
        var people = Substitute.For<IPeopleRepository>();
        people.GetMemberByUserAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns((MemberProfile?)null);
        people.GetStaffByUserAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns((StaffProfile?)null);

        var result = await Handler(user, people, Substitute.For<IBusinessProfileRepository>(), _tenantId)
            .Handle(new GetMyWorkspaceProfileQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.FirstName.Should().Be("Ada");
        result.Value.LastName.Should().Be("Lovelace");
        result.Value.Phone.Should().Be("+15550001111");
        result.Value.DateOfBirth.Should().BeNull();
        result.Value.Gender.Should().BeNull();
    }

    private GetMyWorkspaceProfileQueryHandler Handler(
        UserAccount user,
        IPeopleRepository people,
        IBusinessProfileRepository businesses,
        Guid tenantId)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(_userId);
        actor.TenantId.Returns(tenantId);
        var users = Substitute.For<IUserAccountRepository>();
        users.GetByIdAsync(_userId, Arg.Any<CancellationToken>()).Returns(user);
        return new GetMyWorkspaceProfileQueryHandler(actor, users, people, businesses);
    }
}
