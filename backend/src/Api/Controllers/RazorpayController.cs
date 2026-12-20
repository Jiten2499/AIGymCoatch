using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LifeFitAI.Api.Controllers;

[Authorize]
public sealed class RazorpaySettingsController : ApiControllerBase
{
    public RazorpaySettingsController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("platform/integrations/razorpay")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetRazorpaySettingsQuery(), cancellationToken)).ToActionResult();

    [HttpPut("platform/integrations/razorpay")]
    public async Task<IActionResult> Save(SaveRazorpayBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SaveRazorpaySettingsCommand(body.Environment, body.Enabled, body.UseForCheckout, body.KeyId, body.KeySecret, body.WebhookSecret, body.Currency), cancellationToken)).ToActionResult();

    [HttpPost("platform/integrations/razorpay/test-connection")]
    public async Task<IActionResult> Test(RazorpayEnvironmentBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new TestRazorpayConnectionCommand(body.Environment), cancellationToken)).ToActionResult();

    [HttpPost("platform/integrations/razorpay/enabled")]
    public async Task<IActionResult> Enabled(RazorpayEnabledBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SetRazorpayEnabledCommand(body.Environment, body.Enabled), cancellationToken)).ToActionResult();

    [HttpGet("platform/integrations/razorpay/webhook-info")]
    public async Task<IActionResult> Webhook([FromQuery] string environment, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetRazorpayWebhookInfoQuery(environment), cancellationToken)).ToActionResult();

    [HttpGet("platform/integrations/razorpay/mappings")]
    public async Task<IActionResult> Mappings(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListRazorpayMappingsQuery(), cancellationToken)).ToActionResult();

    [HttpPost("platform/integrations/razorpay/mappings/sync")]
    public async Task<IActionResult> Sync(SyncRazorpayPlanBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SyncRazorpayPlanCommand(body.PlanId, body.BillingPeriod, body.Environment), cancellationToken)).ToActionResult();

    [HttpGet("platform/saas-subscriptions")]
    public async Task<IActionResult> Subscriptions(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListSaasSubscriptionsQuery(), cancellationToken)).ToActionResult();
}

[Authorize]
public sealed class SaasBillingController : ApiControllerBase
{
    public SaasBillingController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("business/billing")]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetMySaasBillingQuery(), cancellationToken)).ToActionResult();
}

[AllowAnonymous]
[EnableRateLimiting("auth")]
public sealed class RazorpayPublicController : ApiControllerBase
{
    public RazorpayPublicController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpPost("public/tenant-signups/checkout")]
    public async Task<IActionResult> Checkout(RazorpayReferenceBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new StartRazorpayCheckoutCommand(body.Reference), cancellationToken)).ToActionResult();

    [HttpPost("public/tenant-signups/checkout/confirm")]
    public async Task<IActionResult> Confirm(RazorpayConfirmBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new ConfirmRazorpayCheckoutCommand(body.Reference, body.RazorpayPaymentId, body.RazorpaySubscriptionId, body.RazorpaySignature), cancellationToken)).ToActionResult();

    [HttpPost("public/tenant-signups/checkout/settle")]
    public async Task<IActionResult> Settle(RazorpayReferenceBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SettleSignupCheckoutCommand(body.Reference), cancellationToken)).ToActionResult();

    [HttpPost("public/tenant-signups/setup-path")]
    public async Task<IActionResult> SetupPath(RazorpayReferenceBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetSignupSetupPathCommand(body.Reference), cancellationToken)).ToActionResult();
}

[AllowAnonymous]
public sealed class RazorpayWebhookController : ApiControllerBase
{
    public RazorpayWebhookController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpPost("webhooks/razorpay/{environment}")]
    public async Task<IActionResult> Receive(string environment, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        var result = await Sender.Send(new ReceiveRazorpayWebhookCommand(environment, Request.Headers["x-razorpay-event-id"].ToString(), Request.Headers["X-Razorpay-Signature"].ToString(), body), cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok() : result.ToActionResult();
    }
}

public sealed record SaveRazorpayBody(string Environment, bool Enabled, bool UseForCheckout, string? KeyId, string? KeySecret, string? WebhookSecret, string? Currency);

public sealed record RazorpayEnvironmentBody(string Environment);

public sealed record RazorpayEnabledBody(string Environment, bool Enabled);

public sealed record SyncRazorpayPlanBody(Guid PlanId, string BillingPeriod, string Environment);

public sealed record RazorpayReferenceBody(string Reference);

public sealed record RazorpayConfirmBody(string Reference, string RazorpayPaymentId, string RazorpaySubscriptionId, string RazorpaySignature);
