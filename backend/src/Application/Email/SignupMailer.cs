using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Email;
using LifeFitAI.Domain.Identity;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Application.Email;

public interface IAccountReadyMailer
{
    Task SendAsync(string email, string name, CancellationToken cancellationToken);
}

public sealed class SignupMailer : ISignupMailer
{
    private readonly IEmailService _email;
    private readonly IEmailTemplateRenderer _templates;
    private readonly IPublicAppLinks _links;
    private readonly ILogger<SignupMailer> _logger;

    public SignupMailer(IEmailService email, IEmailTemplateRenderer templates, IPublicAppLinks links, ILogger<SignupMailer> logger)
    {
        _email = email;
        _templates = templates;
        _links = links;
        _logger = logger;
    }

    public Task SendVerificationAsync(TenantSignup signup, string token, DateTime expiresAt, CancellationToken cancellationToken) =>
        QueueAsync(signup, EmailTemplateKeys.SignupVerification, _links.VerificationUrl(token), $"SignupVerify:{signup.Id:N}:{expiresAt:yyyyMMddHHmmss}", cancellationToken);

    public Task SendReceivedAsync(TenantSignup signup, CancellationToken cancellationToken) =>
        QueueAsync(signup, EmailTemplateKeys.SignupReceived, _links.LoginUrl, $"SignupReceived:{signup.Id:N}", cancellationToken);

    private async Task QueueAsync(TenantSignup signup, string templateKey, string link, string idempotencyKey, CancellationToken cancellationToken)
    {
        try
        {
            var rendered = _templates.Render(templateKey, Values(signup, link));
            var queued = await _email.QueueAsync(
                new EmailMessageRequest(signup.OwnerEmail, rendered.Subject, rendered.HtmlBody, rendered.TextBody, templateKey, PlatformConstants.PlatformTenantId, null, EmailClassifications.Transactional, idempotencyKey, null),
                cancellationToken).ConfigureAwait(false);
            if (queued.IsFailure)
            {
                _logger.LogWarning("Signup email {Template} was not queued", templateKey);
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Signup email {Template} was not queued", templateKey);
        }
    }

    internal static Dictionary<string, string> Values(TenantSignup signup, string link) =>
        new()
        {
            ["name"] = signup.OwnerName,
            ["business"] = signup.BusinessName,
            ["plan"] = signup.PlanNameSnapshot,
            ["period"] = signup.BillingPeriod.ToString(),
            ["link"] = link,
            ["loginUrl"] = link,
        };
}

public sealed class AccountReadyMailer : IAccountReadyMailer
{
    private readonly IEmailService _email;
    private readonly IEmailTemplateRenderer _templates;
    private readonly IPublicAppLinks _links;
    private readonly ILogger<AccountReadyMailer> _logger;

    public AccountReadyMailer(IEmailService email, IEmailTemplateRenderer templates, IPublicAppLinks links, ILogger<AccountReadyMailer> logger)
    {
        _email = email;
        _templates = templates;
        _links = links;
        _logger = logger;
    }

    public async Task SendAsync(string email, string name, CancellationToken cancellationToken)
    {
        try
        {
            var values = new Dictionary<string, string> { ["name"] = name, ["business"] = "your gym", ["loginUrl"] = _links.LoginUrl, ["link"] = _links.LoginUrl };
            var rendered = _templates.Render(EmailTemplateKeys.AccountReady, values);
            await _email.QueueAsync(
                new EmailMessageRequest(email, rendered.Subject, rendered.HtmlBody, rendered.TextBody, EmailTemplateKeys.AccountReady, PlatformConstants.PlatformTenantId, null, EmailClassifications.Transactional, $"AccountReady:{email}:{DateTime.UtcNow:yyyyMMddHHmm}", null),
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Account ready email was not queued");
        }
    }
}
