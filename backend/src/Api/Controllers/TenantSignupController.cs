using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LifeFitAI.Api.Controllers;

[AllowAnonymous]
[EnableRateLimiting("auth")]
public sealed class PublicSignupController : ApiControllerBase
{
    public PublicSignupController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpPost("public/tenant-signups")]
    public async Task<IActionResult> Create(CreateTenantSignupBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new CreateTenantSignupCommand(body.BusinessName, body.BusinessType, body.BusinessEmail, body.BusinessPhone, body.Country, body.State, body.City, body.Address, body.PostalCode, body.Website, body.OwnerName, body.OwnerEmail, body.OwnerPhone, body.Designation, body.PlanId, body.BillingPeriod), cancellationToken)).ToActionResult();

    [HttpPost("public/tenant-signups/verify-email")]
    public async Task<IActionResult> Verify(VerifyTenantSignupBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new VerifyTenantSignupCommand(body.Token), cancellationToken)).ToActionResult();

    [HttpPost("public/tenant-signups/resend-verification")]
    public async Task<IActionResult> Resend(ResendTenantSignupBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new ResendTenantSignupVerificationCommand(body.Reference), cancellationToken)).ToActionResult();

    [HttpGet("public/tenant-signups/status")]
    public async Task<IActionResult> Status([FromQuery] string reference, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetTenantSignupStatusQuery(reference), cancellationToken)).ToActionResult();
}

[Authorize]
public sealed class TenantSignupAdminController : ApiControllerBase
{
    public TenantSignupAdminController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("platform/tenant-signups")]
    public async Task<IActionResult> List(string? status, string? term, int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListTenantSignupsQuery(status, term, page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("platform/tenant-signups/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetTenantSignupQuery(id), cancellationToken)).ToActionResult();

    [HttpPost("platform/tenant-signups/{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new CancelTenantSignupCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("platform/tenant-signups/{id:guid}/expire")]
    public async Task<IActionResult> Expire(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new ExpireTenantSignupCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("platform/tenant-signups/{id:guid}/retry-provisioning")]
    public async Task<IActionResult> Retry(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new RetryTenantSignupCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("platform/tenant-signups/{id:guid}/reconcile-payment")]
    public async Task<IActionResult> ReconcilePayment(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new ReconcileSignupPaymentCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("platform/tenant-signups/{id:guid}/resend-setup")]
    public async Task<IActionResult> ResendSetup(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new ResendTenantSignupSetupCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("platform/tenant-signups/{id:guid}/resend-verification")]
    public async Task<IActionResult> ResendVerification(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new ResendTenantSignupVerificationByAdminCommand(id), cancellationToken)).ToActionResult();
}

public sealed class CreateTenantSignupBody
{
    public string BusinessName { get; set; } = "";
    public string BusinessType { get; set; } = "";
    public string BusinessEmail { get; set; } = "";
    public string BusinessPhone { get; set; } = "";
    public string Country { get; set; } = "";
    public string State { get; set; } = "";
    public string City { get; set; } = "";
    public string Address { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string? Website { get; set; }
    public string OwnerName { get; set; } = "";
    public string OwnerEmail { get; set; } = "";
    public string OwnerPhone { get; set; } = "";
    public string Designation { get; set; } = "";
    public Guid PlanId { get; set; }
    public string BillingPeriod { get; set; } = "";
}

public sealed class VerifyTenantSignupBody
{
    public string Token { get; set; } = "";
}

public sealed class ResendTenantSignupBody
{
    public string Reference { get; set; } = "";
}
