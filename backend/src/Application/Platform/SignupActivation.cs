using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;

namespace LifeFitAI.Application.Platform;

public static class SignupPlanRules
{
    public static bool TryOffer(PlanDefinition? plan, string billingPeriod, out SignupBillingPeriod period, out decimal? price, out string? currency)
    {
        period = default;
        price = null;
        currency = null;
        if (plan is null || plan.Status != PlanStatus.Active || !plan.ShowOnWebsite || plan.AppliesTo is not ("Business" or "Any"))
        {
            return false;
        }

        var free = plan.FreeSelfService && plan.MonthlyPrice is not > 0 && plan.YearlyPrice is not > 0;
        if (free)
        {
            period = SignupBillingPeriod.Free;
            return billingPeriod == "Free";
        }

        if (billingPeriod == "Monthly" && plan.MonthlyPrice is > 0)
        {
            period = SignupBillingPeriod.Monthly;
            price = BusinessPlanLabels.MonthlyTermPrice(plan);
            currency = plan.PublicCurrency;
            return currency is not null;
        }

        if (billingPeriod == "Yearly" && plan.YearlyPrice is > 0)
        {
            period = SignupBillingPeriod.Yearly;
            price = plan.YearlyPrice;
            currency = plan.PublicCurrency;
            return currency is not null;
        }

        return false;
    }
}

public sealed class SignupActivation
{
    private readonly ITenantProvisioningService _provisioning;
    private readonly IAuditLogRepository _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;

    public SignupActivation(ITenantProvisioningService provisioning, IAuditLogRepository audit, IDateTimeProvider clock, IClientContext client)
    {
        _provisioning = provisioning;
        _audit = audit;
        _clock = clock;
        _client = client;
    }

    public async Task<TenantProvisioningResult> ProvisionAsync(TenantSignup signup, PlanDefinition plan, SignupPaymentStatus paymentStatus, CancellationToken cancellationToken, bool allowInactivePlan = false)
    {
        if (signup.CreatedTenantId is Guid existingTenant && signup.CreatedAdministratorId is Guid existingUser)
        {
            return new TenantProvisioningResult(existingTenant, signup.BusinessName, existingUser, signup.OwnerEmail, false, true);
        }

        if (!signup.BeginProvisioning())
        {
            throw new TenantSignupHandler.SignupRejectedException(SignupErrors.Conflict);
        }

        var names = SignupDisplay.SplitName(signup.OwnerName);
        var days = signup.BillingPeriod switch
        {
            SignupBillingPeriod.Yearly => plan.ValidityDays ?? 365,
            SignupBillingPeriod.Monthly => plan.ValidityDays ?? 30,
            _ => plan.ValidityDays,
        };
        var provisioned = await _provisioning.ProvisionCoreAsync(new TenantProvisioningRequest(signup.BusinessName, Enum.Parse<TenantType>(signup.BusinessType), signup.OwnerEmail, names.First, names.Last, signup.OwnerPhone, plan, true, "SelfServiceSignup", signup.BusinessEmail, signup.Website, signup.Address, signup.City, signup.State, signup.Country, signup.PostalCode, signup.CurrencySnapshot ?? plan.PublicCurrency, days, allowInactivePlan), cancellationToken).ConfigureAwait(false);
        if (provisioned.IsFailure)
        {
            throw new TenantSignupHandler.SignupRejectedException(provisioned.Error);
        }

        signup.Complete(provisioned.Value.TenantId, provisioned.Value.AdministratorId, _clock.UtcNow, paymentStatus);
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), provisioned.Value.TenantId, null, "SignupProvisioned", "TenantSignup", signup.Id, null, provisioned.Value.TenantId.ToString(), _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        return provisioned.Value;
    }
}
