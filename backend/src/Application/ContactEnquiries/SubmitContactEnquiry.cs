using FluentValidation;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Application.ContactEnquiries;

public sealed record SubmitContactEnquiryCommand(
    string FullName,
    string Email,
    string PhoneNumber,
    string? BusinessName,
    string EnquiryType,
    string Message,
    bool PrivacyConsent,
    string? Website) : IRequest<Result<ContactEnquiryReceipt>>;

public sealed class SubmitContactEnquiryValidator : AbstractValidator<SubmitContactEnquiryCommand>
{
    public SubmitContactEnquiryValidator()
    {
        RuleFor(command => command.FullName)
            .Must(value => ContactInput.Clean(value).Length is >= 2 and <= 120).WithMessage("Enter your full name (2 to 120 characters).")
            .Must(value => !ContactInput.HasMarkup(value) && ContactInput.LinkCount(value) == 0).WithMessage("Your name cannot contain links or angle brackets.");
        RuleFor(command => command.Email)
            .Must(ContactInput.IsEmail).WithMessage("Enter a valid business email address.");
        RuleFor(command => command.PhoneNumber)
            .Must(ContactInput.IsPhone).WithMessage("Enter a phone number with country code, for example +91 98765 43210.");
        RuleFor(command => command.BusinessName)
            .Must(value => ContactInput.Clean(value).Length <= 160).WithMessage("Keep the business name under 160 characters.")
            .Must(value => !ContactInput.HasMarkup(value)).WithMessage("The business name cannot contain angle brackets.");
        RuleFor(command => command.EnquiryType)
            .Must(ContactEnquiryTypes.IsKnown).WithMessage("Choose an enquiry type.");
        RuleFor(command => command.Message)
            .Must(value => ContactInput.Clean(value).Length is >= ContactInput.MessageMinLength and <= ContactInput.MessageMaxLength)
            .WithMessage($"Write a message between {ContactInput.MessageMinLength} and {ContactInput.MessageMaxLength} characters.")
            .Must(value => ContactInput.LinkCount(value) <= ContactInput.MaxLinks).WithMessage($"Include at most {ContactInput.MaxLinks} links in your message.");
        RuleFor(command => command.PrivacyConsent)
            .Equal(true).WithMessage("Agree to the privacy policy so we can respond to your enquiry.");
    }
}

public sealed class SubmitContactEnquiryHandler : IRequestHandler<SubmitContactEnquiryCommand, Result<ContactEnquiryReceipt>>
{
    private readonly IContactEnquiryStore _store;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ContactEnquiryMailer _mailer;
    private readonly ILogger<SubmitContactEnquiryHandler> _logger;

    public SubmitContactEnquiryHandler(
        IContactEnquiryStore store,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IEmailService email,
        IEmailTemplateRenderer templates,
        IPublicAppLinks links,
        ILogger<SubmitContactEnquiryHandler> logger)
    {
        _store = store;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger;
        _mailer = new ContactEnquiryMailer(email, templates, links, logger);
    }

    public async Task<Result<ContactEnquiryReceipt>> Handle(SubmitContactEnquiryCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Website))
        {
            _logger.LogInformation("Contact enquiry discarded by the spam filter");
            return Result.Success(new ContactEnquiryReceipt(ContactInput.NewEnquiryNumber(now)));
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var message = ContactInput.Clean(request.Message);
        var hash = ContactInput.Hash(email, request.EnquiryType, message);
        var duplicate = await _store.FindDuplicateAsync(hash, now - ContactInput.DuplicateWindow, cancellationToken).ConfigureAwait(false);
        if (duplicate is not null)
        {
            _logger.LogInformation("Duplicate contact enquiry matched {EnquiryNumber}", duplicate.EnquiryNumber);
            return Result.Success(new ContactEnquiryReceipt(duplicate.EnquiryNumber));
        }

        var businessName = ContactInput.Clean(request.BusinessName);
        var enquiry = ContactEnquiry.Submit(
            Guid.NewGuid(),
            ContactInput.NewEnquiryNumber(now),
            ContactInput.Clean(request.FullName),
            email,
            ContactInput.NormalizePhone(request.PhoneNumber),
            businessName.Length == 0 ? null : businessName,
            request.EnquiryType,
            message,
            hash);
        await _store.AddAsync(enquiry, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Contact enquiry {EnquiryNumber} received for {EnquiryType}", enquiry.EnquiryNumber, enquiry.EnquiryType);

        await NotifyAsync(enquiry, CancellationToken.None).ConfigureAwait(false);
        return Result.Success(new ContactEnquiryReceipt(enquiry.EnquiryNumber));
    }

    private async Task NotifyAsync(ContactEnquiry enquiry, CancellationToken cancellationToken)
    {
        try
        {
            var settings = await _store.GetSettingsAsync(cancellationToken).ConfigureAwait(false) ?? ContactEnquirySetting.CreateDefault(_clock.UtcNow);
            var outcome = await _mailer.QueueNotificationAsync(enquiry, settings, null, cancellationToken).ConfigureAwait(false);
            enquiry.RecordNotification(outcome.Status, outcome.DeliveryLogId);
            await _mailer.QueueAcknowledgementAsync(enquiry, settings, cancellationToken).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Contact enquiry {EnquiryNumber} was saved but its notification state was not", enquiry.EnquiryNumber);
        }
    }
}
