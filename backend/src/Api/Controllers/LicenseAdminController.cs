using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Billing;
using LifeFitAI.Application.Licensing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeFitAI.Api.Controllers;

[Authorize]
public sealed class LicenseAdminController : ApiControllerBase
{
    public LicenseAdminController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("licenses/pool")]
    public async Task<IActionResult> Pool(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetLicensePoolQuery(), cancellationToken)).ToActionResult();

    [HttpGet("licenses/assignments")]
    public async Task<IActionResult> Assignments(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListLicenseAssignmentsQuery(), cancellationToken)).ToActionResult();

    [HttpPost("licenses/assignments")]
    public async Task<IActionResult> Assign([FromBody] AssignLicenseBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new AssignUserLicenseCommand(body.UserId), cancellationToken)).ToActionResult();

    [HttpPost("licenses/assignments/{id:guid}/revoke")]
    public async Task<IActionResult> RevokeAssignment(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new RevokeUserLicenseCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("mobile/plans/personal")]
    public async Task<IActionResult> PersonalPlans(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListPersonalPlansQuery(), cancellationToken)).ToActionResult();

    [HttpPost("mobile/plans/personal/{id:guid}/select")]
    public async Task<IActionResult> SelectPersonalPlan(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new SelectPersonalPlanCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("mobile/billing/google-play/intent")]
    public async Task<IActionResult> CreateGooglePlayPurchaseIntent([FromBody] CreateGooglePlayPurchaseIntentBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new CreateGooglePlayPurchaseIntentCommand(body.PlanId), cancellationToken)).ToActionResult();

    [HttpPost("mobile/billing/google-play/verify")]
    public async Task<IActionResult> VerifyGooglePlayPurchase([FromBody] VerifyGooglePlayPurchaseBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new VerifyGooglePlayPurchaseCommand(body.PurchaseIntentId, body.ProductId, body.PurchaseToken), cancellationToken)).ToActionResult();

    [HttpPost("mobile/billing/google-play/restore")]
    public async Task<IActionResult> RestoreGooglePlayPurchase([FromBody] RestoreGooglePlayPurchaseBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new RestoreGooglePlayPurchaseCommand(body.ProductId, body.PurchaseToken), cancellationToken)).ToActionResult();

    [HttpGet("platform/plans")]
    public async Task<IActionResult> Plans(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListPlansQuery(), cancellationToken)).ToActionResult();

    [HttpPost("platform/plans")]
    public async Task<IActionResult> CreatePlan([FromBody] CreatePlanBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new CreatePlanCommand(body.Code, body.Name, body.Description, body.AppliesTo, body.SortOrder, body.BaseCapacity, body.ShowInGrowFit, body.DisplayName, body.ShortDescription, body.BadgeText, body.HighlightRecommended, body.PurchaseType ?? "Free", body.GooglePlayProductId, body.GooglePlayBasePlanId, body.ValidityDays, body.ActivateNow, body.Price, body.Currency, body.IsConsumable, body.ShowOnWebsite, body.MonthlyPrice, body.YearlyPrice, body.PublicCurrency, body.FreeSelfService, body.MonthlyListPrice, body.YearlyListPrice), cancellationToken)).ToActionResult();

    [HttpPut("platform/plans/{id:guid}")]
    public async Task<IActionResult> UpdatePlan(Guid id, [FromBody] UpdatePlanBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new UpdatePlanCommand(id, body.Name, body.Description, body.AppliesTo, body.SortOrder, body.BaseCapacity, body.ShowInGrowFit, body.DisplayName, body.ShortDescription, body.BadgeText, body.HighlightRecommended, body.PurchaseType ?? "Free", body.GooglePlayProductId, body.GooglePlayBasePlanId, body.ValidityDays, body.Price, body.Currency, body.IsConsumable, body.ShowOnWebsite, body.MonthlyPrice, body.YearlyPrice, body.PublicCurrency, body.FreeSelfService, body.MonthlyListPrice, body.YearlyListPrice), cancellationToken)).ToActionResult();

    [HttpPost("platform/plans/{id:guid}/activate")]
    public async Task<IActionResult> ActivatePlan(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new ActivatePlanCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("platform/plans/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivatePlan(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new DeactivatePlanCommand(id), cancellationToken)).ToActionResult();

    [HttpPost("platform/plans/{id:guid}/retire")]
    public async Task<IActionResult> RetirePlan(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new RetirePlanCommand(id), cancellationToken)).ToActionResult();

    [HttpDelete("platform/plans/{id:guid}")]
    public async Task<IActionResult> DeletePlan(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new DeletePlanCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("platform/plans/{id:guid}/usage")]
    public async Task<IActionResult> PlanUsage(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetPlanUsageQuery(id), cancellationToken)).ToActionResult();

    [HttpPut("platform/plans/{id:guid}/features")]
    public async Task<IActionResult> SetFeature(Guid id, [FromBody] PlanFeatureBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new SetPlanFeatureCommand(id, body.FeatureCode, body.Enabled), cancellationToken)).ToActionResult();

    [HttpPost("platform/licenses/{id:guid}/extend")]
    public async Task<IActionResult> Extend(Guid id, [FromBody] ExtendLicenseBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new ExtendTenantLicenseCommand(id, body.ExpiresAt), cancellationToken)).ToActionResult();

    [HttpPost("platform/licenses/{id:guid}/revoke")]
    public async Task<IActionResult> RevokeLicense(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new RevokeTenantLicenseCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("platform/licenses/expiring")]
    public async Task<IActionResult> Expiring(int? withinDays, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListExpiringLicensesQuery(withinDays ?? 30), cancellationToken)).ToActionResult();

    [HttpGet("platform/features")]
    public async Task<IActionResult> Features(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListFeatureCatalogQuery(), cancellationToken)).ToActionResult();

    [HttpGet("platform/plans/{id:guid}")]
    public async Task<IActionResult> Plan(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetPlanDetailQuery(id), cancellationToken)).ToActionResult();

    [HttpGet("platform/licenses")]
    public async Task<IActionResult> Licenses(int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListTenantLicensesQuery(page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("platform/licenses/personal")]
    public async Task<IActionResult> PersonalSubscriptions(int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListPersonalSubscriptionsQuery(page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("platform/licenses/{id:guid}")]
    public async Task<IActionResult> License(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetTenantLicenseQuery(id), cancellationToken)).ToActionResult();

    [HttpGet("platform/audit")]
    public async Task<IActionResult> Audit(int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListAuditQuery(page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("platform/tenants/{tenantId:guid}/members")]
    public async Task<IActionResult> Members(Guid tenantId, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListTenantMembersQuery(tenantId), cancellationToken)).ToActionResult();

    [HttpGet("platform/tenants/{tenantId:guid}/license-assignments")]
    public async Task<IActionResult> TenantAssignments(Guid tenantId, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListTenantAssignmentsQuery(tenantId), cancellationToken)).ToActionResult();

    [HttpPost("platform/tenants/{tenantId:guid}/plan")]
    public async Task<IActionResult> AssignTenantPlan(Guid tenantId, [FromBody] AssignPlanBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new AssignTenantPlanCommand(tenantId, body.PlanId), cancellationToken)).ToActionResult();

    [HttpPost("platform/users/{userId:guid}/plan")]
    public async Task<IActionResult> AssignUserPlan(Guid userId, [FromBody] AssignPlanBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new AssignUserPlanCommand(userId, body.PlanId), cancellationToken)).ToActionResult();

    [HttpPost("platform/users/{userId:guid}/plan/revoke")]
    public async Task<IActionResult> RevokeUserPlan(Guid userId, CancellationToken cancellationToken) =>
        (await Sender.Send(new RevokeUserPlanCommand(userId), cancellationToken)).ToActionResult();

    [HttpPost("platform/tenants/{tenantId:guid}/license-assignments")]
    public async Task<IActionResult> AssignSeat(Guid tenantId, [FromBody] AssignLicenseBody body, CancellationToken cancellationToken) =>
        (await Sender.Send(new AssignPlatformSeatCommand(tenantId, body.UserId), cancellationToken)).ToActionResult();

    [HttpPost("platform/license-assignments/{id:guid}/revoke")]
    public async Task<IActionResult> RevokeSeat(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new RevokePlatformSeatCommand(id), cancellationToken)).ToActionResult();
}

public sealed record AssignLicenseBody(Guid UserId);

public sealed record AssignPlanBody(Guid PlanId);

public sealed class CreatePlanBody
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string AppliesTo { get; set; } = "Personal";
    public int SortOrder { get; set; }
    public int BaseCapacity { get; set; }
    public bool ShowInGrowFit { get; set; }
    public string? DisplayName { get; set; }
    public string? ShortDescription { get; set; }
    public string? BadgeText { get; set; }
    public bool HighlightRecommended { get; set; }
    public string? PurchaseType { get; set; } = "Free";
    public string? GooglePlayProductId { get; set; }
    public string? GooglePlayBasePlanId { get; set; }
    public int? ValidityDays { get; set; }
    public bool ActivateNow { get; set; } = true;
    public decimal? Price { get; set; }
    public string? Currency { get; set; }
    public bool IsConsumable { get; set; }
    public bool ShowOnWebsite { get; set; }
    public decimal? MonthlyPrice { get; set; }
    public decimal? YearlyPrice { get; set; }
    public string? PublicCurrency { get; set; }
    public bool FreeSelfService { get; set; }
    public decimal? MonthlyListPrice { get; set; }
    public decimal? YearlyListPrice { get; set; }
}

public sealed class UpdatePlanBody
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string AppliesTo { get; set; } = "Personal";
    public int SortOrder { get; set; }
    public int BaseCapacity { get; set; }
    public bool ShowInGrowFit { get; set; }
    public string? DisplayName { get; set; }
    public string? ShortDescription { get; set; }
    public string? BadgeText { get; set; }
    public bool HighlightRecommended { get; set; }
    public string? PurchaseType { get; set; } = "Free";
    public string? GooglePlayProductId { get; set; }
    public string? GooglePlayBasePlanId { get; set; }
    public int? ValidityDays { get; set; }
    public decimal? Price { get; set; }
    public string? Currency { get; set; }
    public bool IsConsumable { get; set; }
    public bool ShowOnWebsite { get; set; }
    public decimal? MonthlyPrice { get; set; }
    public decimal? YearlyPrice { get; set; }
    public string? PublicCurrency { get; set; }
    public bool FreeSelfService { get; set; }
    public decimal? MonthlyListPrice { get; set; }
    public decimal? YearlyListPrice { get; set; }
}

public sealed record PlanFeatureBody(string FeatureCode, bool Enabled);

public sealed record ExtendLicenseBody(DateTime? ExpiresAt);

public sealed class CreateGooglePlayPurchaseIntentBody
{
    public Guid PlanId { get; set; }
}

public sealed class VerifyGooglePlayPurchaseBody
{
    public Guid PurchaseIntentId { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public string PurchaseToken { get; set; } = string.Empty;
}

public sealed class RestoreGooglePlayPurchaseBody
{
    public string ProductId { get; set; } = string.Empty;
    public string PurchaseToken { get; set; } = string.Empty;
}
