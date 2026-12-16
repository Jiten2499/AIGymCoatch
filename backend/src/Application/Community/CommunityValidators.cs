using FluentValidation;
using LifeFitAI.Domain.Community;

namespace LifeFitAI.Application.Community;

public sealed class CreateCommunityPostCommandValidator : AbstractValidator<CreateCommunityPostCommand>
{
    public CreateCommunityPostCommandValidator()
    {
        RuleFor(command => command.PostType).NotEmpty().MaximumLength(32);
        RuleFor(command => command.Caption).MaximumLength(CommunityText.CaptionLimit);
        RuleFor(command => command.ClientRequestId).MaximumLength(64);
        RuleFor(command => command.AchievementKey).MaximumLength(80);
    }
}

public sealed class AddCommunityCommentCommandValidator : AbstractValidator<AddCommunityCommentCommand>
{
    public AddCommunityCommentCommandValidator()
    {
        RuleFor(command => command.Content).NotEmpty().MaximumLength(CommunityText.CommentLimit);
    }
}

public sealed class CreateCommunityReportCommandValidator : AbstractValidator<CreateCommunityReportCommand>
{
    public CreateCommunityReportCommandValidator()
    {
        RuleFor(command => command.TargetType).NotEmpty();
        RuleFor(command => command.Reason).NotEmpty();
        RuleFor(command => command.Description).MaximumLength(CommunityText.ReportLimit);
    }
}
