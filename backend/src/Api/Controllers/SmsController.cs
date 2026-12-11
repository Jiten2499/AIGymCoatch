using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Sms;
using LifeFitAI.Domain.Sms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeFitAI.Api.Controllers;

[Authorize]
public sealed class SmsController : ApiControllerBase
{
    public SmsController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("sms/configuration")]
    public async Task<IActionResult> GetConfiguration(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetSmsConfigurationQuery(), cancellationToken)).ToActionResult();

    [HttpPut("sms/configuration")]
    public async Task<IActionResult> SaveConfiguration([FromBody] SaveSmsConfigurationBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SaveSmsConfigurationCommand(
            body.IsEnabled,
            body.AuthKey,
            body.SenderId,
            body.DltEntityId,
            body.BaseUrl,
            body.DefaultCountryCode,
            body.AllowedCountryCodes,
            body.RequestTimeoutSeconds,
            body.MaxDeliveryAttempts,
            body.RetryBaseDelaySeconds,
            body.Otp,
            body.PasswordReset,
            body.MembershipActivated,
            body.PaymentConfirmation,
            body.MembershipExpiry,
            body.AppointmentReminder,
            body.Test), cancellationToken)).ToActionResult();

    [HttpPost("sms/configuration/enabled")]
    public async Task<IActionResult> SetEnabled([FromBody] SetSmsEnabledBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SetSmsProviderEnabledCommand(body.IsEnabled), cancellationToken)).ToActionResult();

    [HttpGet("sms/delivery-logs")]
    public async Task<IActionResult> ListDeliveryLogs(
        [FromQuery] string? status,
        [FromQuery] string? templateCode,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken) =>
        (await Sender.Send(new ListSmsDeliveryLogsQuery(status, templateCode, page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpPost("sms/configuration/test-sms")]
    public async Task<IActionResult> SendTestSms([FromBody] SendConfiguredTestSmsBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SendConfiguredTestSmsCommand(body.RecipientPhone, body.TemplateCode, body.Variables), cancellationToken)).ToActionResult();

    [HttpPost("sms/phone/otp/send")]
    public async Task<IActionResult> SendPhoneOtp([FromBody] SendPhoneOtpBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SendPhoneVerificationOtpCommand(body.Phone, body.Purpose ?? PhoneVerificationPurposes.PhoneVerification), cancellationToken)).ToActionResult();

    [HttpPost("sms/phone/otp/verify")]
    public async Task<IActionResult> VerifyPhoneOtp([FromBody] VerifyPhoneOtpBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new VerifyPhoneOtpCommand(body.Phone, body.Code, body.Purpose ?? PhoneVerificationPurposes.PhoneVerification), cancellationToken)).ToActionResult();
}

[AllowAnonymous]
public sealed class SmsWebhookController : ApiControllerBase
{
    public SmsWebhookController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpPost("sms/webhooks/msg91")]
    public async Task<IActionResult> Msg91(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        var auth = Request.Headers.Authorization.FirstOrDefault()
            ?? Request.Headers["X-Msg91-Webhook-Token"].FirstOrDefault();
        var result = await Sender.Send(new ProcessSmsDeliveryWebhookCommand(body, auth), cancellationToken).ConfigureAwait(false);
        return result.IsFailure ? Unauthorized() : Ok();
    }
}

public sealed record SaveSmsConfigurationBody(
    bool IsEnabled,
    string? AuthKey,
    string SenderId,
    string DltEntityId,
    string BaseUrl,
    string DefaultCountryCode,
    string AllowedCountryCodes,
    int RequestTimeoutSeconds,
    int MaxDeliveryAttempts,
    int RetryBaseDelaySeconds,
    SmsTemplateMappingInput Otp,
    SmsTemplateMappingInput PasswordReset,
    SmsTemplateMappingInput MembershipActivated,
    SmsTemplateMappingInput PaymentConfirmation,
    SmsTemplateMappingInput MembershipExpiry,
    SmsTemplateMappingInput AppointmentReminder,
    SmsTemplateMappingInput Test);

public sealed record SetSmsEnabledBody(bool IsEnabled);

public sealed record SendConfiguredTestSmsBody(string RecipientPhone, string TemplateCode, Dictionary<string, string>? Variables);

public sealed record SendPhoneOtpBody(string Phone, string? Purpose);

public sealed record VerifyPhoneOtpBody(string Phone, string Code, string? Purpose);
