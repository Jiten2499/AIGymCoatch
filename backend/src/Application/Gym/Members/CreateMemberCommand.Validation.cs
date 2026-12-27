using FluentValidation;
using LifeFitAI.Application.Gym.Payments;
using LifeFitAI.Domain.Gym;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Gym.Members;

public sealed record CreateMemberCommand(
    string Email,
    string? Password,
    string FirstName,
    string LastName,
    string? Phone,
    Guid? BranchId,
    Guid? PlanId,
    DateOnly? StartDate,
    bool AutoRenew,
    DateOnly? DateOfBirth = null,
    string? Gender = null,
    string? EmergencyContactName = null,
    string? EmergencyContactPhone = null,
    string? EmergencyContactRelationship = null,
    string? Address = null,
    string? City = null,
    string? State = null,
    string? PostalCode = null,
    DateOnly? JoinDate = null,
    string? FitnessGoal = null,
    Guid? AssignedTrainerId = null,
    ProfileStatus Status = ProfileStatus.Active,
    bool AssignAppAccess = false,
    Guid? AppSubscriptionId = null,
    bool EnableBasicAppAccess = false,
    InitialMembershipPayment? InitialPayment = null,
    Guid? PtPackageId = null,
    bool SendActivationLink = false) : IRequest<Result<MemberResponse>>;

public sealed class CreateMemberCommandValidator : AbstractValidator<CreateMemberCommand>
{
    public CreateMemberCommandValidator()
    {
        RuleFor(command => command.Email).EmailAddress().WithMessage("Enter a valid email address.").When(command => !string.IsNullOrWhiteSpace(command.Email));
        RuleFor(command => command.Email).NotEmpty().WithMessage("Enter the member's email address to give app access.").When(command => command.AssignAppAccess || command.EnableBasicAppAccess);
        RuleFor(command => command.FirstName).NotEmpty().WithMessage("Enter the member's first name.").MaximumLength(100);
        RuleFor(command => command.LastName).NotEmpty().WithMessage("Enter the member's last name.").MaximumLength(100);
        RuleFor(command => command.Phone).Cascade(CascadeMode.Stop).NotEmpty().WithMessage("Enter the member's mobile number.")
            .Must(MemberFieldRules.Phone).WithMessage("Enter a valid mobile number with 7 to 31 characters, using digits, spaces, or hyphens and an optional leading +.");
        RuleFor(command => command.Gender).Must(MemberFieldRules.Gender).WithMessage("Select a valid gender.");
        RuleFor(command => command.EmergencyContactName).MaximumLength(200);
        RuleFor(command => command.EmergencyContactPhone).Must(MemberFieldRules.Phone).WithMessage("Enter a valid emergency contact mobile number.");
        RuleFor(command => command.EmergencyContactRelationship).MaximumLength(64);
        RuleFor(command => command.Address).MaximumLength(300);
        RuleFor(command => command.FitnessGoal).Must(goal => MemberMaps.TryGoal(goal, out _)).WithMessage("Select a valid fitness goal.");
        RuleFor(command => command.DateOfBirth).Must(date => date is null || date <= DateOnly.FromDateTime(DateTime.UtcNow)).WithMessage("Date of birth cannot be in the future.");
        RuleFor(command => command.JoinDate).Cascade(CascadeMode.Stop).NotNull().WithMessage("Enter the member's join date.")
            .Must(date => date <= DateOnly.FromDateTime(DateTime.UtcNow)).WithMessage("Join date cannot be in the future.");
        RuleFor(command => command.PlanId).NotEmpty().WithMessage("Select a membership plan for the chosen branch.").When(command => command.BranchId.HasValue);
        RuleFor(command => command.AppSubscriptionId).NotEmpty().WithMessage("Select an app subscription to assign app access.").When(command => command.AssignAppAccess);
        RuleFor(command => command.PlanId).NotEmpty().WithMessage("Select a membership plan for the initial payment.").When(command => command.InitialPayment is not null);
        RuleFor(command => command.InitialPayment!.Amount).Must(MembershipPaymentRules.Amount).WithMessage("Enter a valid initial payment amount.").When(command => command.InitialPayment is not null);
        RuleFor(command => command.InitialPayment!.ReferenceNumber)
            .NotEmpty()
            .When(command => command.InitialPayment is not null && MembershipPaymentRules.RequiresReference(command.InitialPayment.PaymentMethod));
    }
}
