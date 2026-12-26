using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed record GetRazorpaySettingsQuery : IRequest<Result<IReadOnlyList<RazorpaySettingView>>>;

public sealed record SaveRazorpaySettingsCommand(string Environment, bool Enabled, bool UseForCheckout, string? KeyId, string? KeySecret, string? WebhookSecret, string? Currency) : IRequest<Result<RazorpaySettingView>>;

public sealed record TestRazorpayConnectionCommand(string Environment) : IRequest<Result<RazorpaySettingView>>;

public sealed record SetRazorpayEnabledCommand(string Environment, bool Enabled) : IRequest<Result<RazorpaySettingView>>;

public sealed record GetRazorpayWebhookInfoQuery(string Environment) : IRequest<Result<RazorpayWebhookInfo>>;

public sealed record ListRazorpayMappingsQuery : IRequest<Result<IReadOnlyList<RazorpayPlanMapping>>>;

public sealed record SyncRazorpayPlanCommand(Guid PlanId, string BillingPeriod, string Environment) : IRequest<Result>;

public sealed class SaveRazorpaySettingsValidator : AbstractValidator<SaveRazorpaySettingsCommand>
{
    public SaveRazorpaySettingsValidator()
    {
        RuleFor(command => command.Environment).Must(value => value is RazorpayEnvironmentSetting.Test or RazorpayEnvironmentSetting.Live);
        RuleFor(command => command.Currency).NotEmpty().Length(3);
    }
}

public sealed class RazorpaySettingsHandler :
    IRequestHandler<GetRazorpaySettingsQuery, Result<IReadOnlyList<RazorpaySettingView>>>,
    IRequestHandler<SaveRazorpaySettingsCommand, Result<RazorpaySettingView>>,
    IRequestHandler<TestRazorpayConnectionCommand, Result<RazorpaySettingView>>,
    IRequestHandler<SetRazorpayEnabledCommand, Result<RazorpaySettingView>>,
    IRequestHandler<GetRazorpayWebhookInfoQuery, Result<RazorpayWebhookInfo>>,
    IRequestHandler<ListRazorpayMappingsQuery, Result<IReadOnlyList<RazorpayPlanMapping>>>,
    IRequestHandler<SyncRazorpayPlanCommand, Result>
{
    public static readonly string[] WebhookEvents = ["payment.captured", "payment.failed", "order.paid", "subscription.authenticated", "subscription.activated", "subscription.charged", "subscription.pending", "subscription.halted", "subscription.cancelled", "subscription.completed", "subscription.paused", "subscription.resumed"];

    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly IRazorpayStore _store;
    private readonly IRazorpaySecretProtector _secrets;
    private readonly IRazorpayGateway _gateway;
    private readonly ILicenseAdminStore _plans;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;
    private readonly IRazorpayLinks _links;

    public RazorpaySettingsHandler(ICurrentActor actor, IRoleRepository roles, IPermissionService permissions, IRazorpayStore store, IRazorpaySecretProtector secrets, IRazorpayGateway gateway, ILicenseAdminStore plans, IAuditLogRepository audit, IUnitOfWork unitOfWork, IDateTimeProvider clock, IClientContext client, IRazorpayLinks links)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _store = store;
        _secrets = secrets;
        _gateway = gateway;
        _plans = plans;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
        _links = links;
    }

    public async Task<Result<IReadOnlyList<RazorpaySettingView>>> Handle(GetRazorpaySettingsQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<IReadOnlyList<RazorpaySettingView>>(denied.Error);
        }

        var rows = await EnsureAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success<IReadOnlyList<RazorpaySettingView>>(rows.Select(View).ToArray());
    }

    public async Task<Result<RazorpaySettingView>> Handle(SaveRazorpaySettingsCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<RazorpaySettingView>(denied.Error);
        }

        var setting = await RequireAsync(request.Environment, cancellationToken).ConfigureAwait(false);
        if (request.UseForCheckout)
        {
            foreach (var other in await _store.ListSettingsAsync(cancellationToken).ConfigureAwait(false))
            {
                if (other.Environment != setting.Environment)
                {
                    other.ClearCheckout();
                }
            }
        }

        var currency = request.Currency!.Trim().ToUpperInvariant();
        setting.Save(request.Enabled, request.UseForCheckout, request.KeyId, string.IsNullOrWhiteSpace(request.KeySecret) ? null : _secrets.Protect(request.KeySecret.Trim()), string.IsNullOrWhiteSpace(request.WebhookSecret) ? null : _secrets.Protect(request.WebhookSecret.Trim()), currency, _clock.UtcNow);
        await AuditAsync("RazorpaySettingsSaved", setting.Environment, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(View(setting));
    }

    public async Task<Result<RazorpaySettingView>> Handle(TestRazorpayConnectionCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<RazorpaySettingView>(denied.Error);
        }

        var setting = await _store.SettingAsync(request.Environment, cancellationToken).ConfigureAwait(false);
        var secret = setting?.ProtectedKeySecret is string protectedSecret ? _secrets.Unprotect(protectedSecret) : null;
        if (setting is null || string.IsNullOrWhiteSpace(setting.KeyId) || string.IsNullOrWhiteSpace(secret))
        {
            return Result.Failure<RazorpaySettingView>(SignupErrors.RazorpayNotReady);
        }

        var tested = await _gateway.TestAsync(setting.KeyId, secret, cancellationToken).ConfigureAwait(false);
        setting.RecordConnection(tested.IsSuccess, tested.IsSuccess ? "Connection successful." : tested.Error.Description, _clock.UtcNow);
        await AuditAsync("RazorpayConnectionTested", setting.Environment, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return tested.IsSuccess ? Result.Success(View(setting)) : Result.Failure<RazorpaySettingView>(tested.Error);
    }

    public async Task<Result<RazorpaySettingView>> Handle(SetRazorpayEnabledCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<RazorpaySettingView>(denied.Error);
        }

        var setting = await RequireAsync(request.Environment, cancellationToken).ConfigureAwait(false);
        setting.SetEnabled(request.Enabled, _clock.UtcNow);
        await AuditAsync(request.Enabled ? "RazorpayEnabled" : "RazorpayDisabled", setting.Environment, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(View(setting));
    }

    public async Task<Result<RazorpayWebhookInfo>> Handle(GetRazorpayWebhookInfoQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<RazorpayWebhookInfo>(denied.Error);
        }

        var setting = await _store.SettingAsync(request.Environment, cancellationToken).ConfigureAwait(false);
        return Result.Success(new RazorpayWebhookInfo(request.Environment, _links.WebhookUrl(request.Environment), setting?.ProtectedWebhookSecret is not null, WebhookEvents));
    }

    public async Task<Result<IReadOnlyList<RazorpayPlanMapping>>> Handle(ListRazorpayMappingsQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<IReadOnlyList<RazorpayPlanMapping>>(denied.Error);
        }

        return Result.Success(await _store.MappingsAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result> Handle(SyncRazorpayPlanCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return denied;
        }

        var period = request.BillingPeriod is "Monthly" or "Yearly" ? request.BillingPeriod : null;
        var plan = await _plans.GetPlanAsync(request.PlanId, cancellationToken).ConfigureAwait(false);
        var price = period == "Monthly" ? (plan is null ? null : BusinessPlanLabels.MonthlyTermPrice(plan)) : plan?.YearlyPrice;
        var months = period == "Monthly" ? BusinessPlanLabels.TermMonths(plan?.ValidityDays) : 12;
        if (plan is null || period is null || plan.Status != PlanStatus.Active || !RazorpayMoney.TryMinor(price ?? 0, plan.PublicCurrency, out var minor, out var currency))
        {
            return Result.Failure(SignupErrors.PlanUnavailable);
        }

        var setting = await _store.SettingAsync(request.Environment, cancellationToken).ConfigureAwait(false);
        var secret = setting?.ProtectedKeySecret is string protectedSecret ? _secrets.Unprotect(protectedSecret) : null;
        if (setting is null || !setting.Enabled || string.IsNullOrWhiteSpace(setting.KeyId) || string.IsNullOrWhiteSpace(secret))
        {
            return Result.Failure(SignupErrors.RazorpayNotReady);
        }

        var current = await _store.ActiveMappingAsync(plan.Id, period, setting.Environment, cancellationToken).ConfigureAwait(false);
        if (current is not null && current.AmountMinorUnits == minor && current.Currency == currency && current.RazorpayPlanId is not null && RazorpayPlanTerm.Months(current) == months)
        {
            return Result.Success();
        }

        var version = await _store.NextMappingVersionAsync(plan.Id, period, setting.Environment, cancellationToken).ConfigureAwait(false);
        var syncKey = RazorpayPlanTerm.SyncKey(plan.Id, period, months, setting.Environment, version);
        var mapping = RazorpayPlanMapping.Start(Guid.NewGuid(), plan.Id, period, setting.Environment, minor, currency, version, syncKey, _actor.UserId, _clock.UtcNow);
        await _store.AddMappingAsync(mapping, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var remote = period == "Monthly"
            ? await _gateway.CreatePlanAsync(setting.KeyId, secret, "monthly", months, minor, currency, $"{plan.Name} · {BusinessPlanLabels.TermLabel(months)}", syncKey, cancellationToken).ConfigureAwait(false)
            : await _gateway.CreatePlanAsync(setting.KeyId, secret, "yearly", 1, minor, currency, $"{plan.Name} · 1 year", syncKey, cancellationToken).ConfigureAwait(false);
        if (remote.IsFailure)
        {
            var existing = await _gateway.FindPlanIdAsync(setting.KeyId, secret, syncKey, cancellationToken).ConfigureAwait(false);
            if (existing.IsFailure || string.IsNullOrWhiteSpace(existing.Value))
            {
                mapping.Fail(_clock.UtcNow);
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return Result.Failure(remote.Error);
            }

            remote = Result.Success(existing.Value);
        }

        current?.Supersede();
        mapping.Activate(remote.Value, _clock.UtcNow);
        await AuditAsync("RazorpayPlanSynced", syncKey, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<IReadOnlyList<RazorpayEnvironmentSetting>> EnsureAsync(CancellationToken cancellationToken)
    {
        var rows = await _store.ListSettingsAsync(cancellationToken).ConfigureAwait(false);
        if (rows.Count == 2)
        {
            return rows;
        }

        if (rows.All(row => row.Environment != RazorpayEnvironmentSetting.Test))
        {
            await _store.AddSettingAsync(RazorpayEnvironmentSetting.Create(RazorpayEnvironmentSetting.Test, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        }

        if (rows.All(row => row.Environment != RazorpayEnvironmentSetting.Live))
        {
            await _store.AddSettingAsync(RazorpayEnvironmentSetting.Create(RazorpayEnvironmentSetting.Live, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await _store.ListSettingsAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<RazorpayEnvironmentSetting> RequireAsync(string environment, CancellationToken cancellationToken)
    {
        await EnsureAsync(cancellationToken).ConfigureAwait(false);
        return (await _store.SettingAsync(environment, cancellationToken).ConfigureAwait(false))!;
    }

    private async Task<Result> GateAsync(CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure(IdentityErrors.InvalidCredentials);
        }

        var roles = await _roles.GetRoleNamesAsync(userId, tenantId, cancellationToken).ConfigureAwait(false);
        return roles.Contains(RoleNames.SuperAdmin, StringComparer.Ordinal) && await _permissions.HasPermissionAsync(userId, tenantId, PermissionCodes.PlatformAdmin, cancellationToken).ConfigureAwait(false)
            ? Result.Success()
            : Result.Failure(IdentityErrors.Forbidden);
    }

    private Task AuditAsync(string action, string value, CancellationToken cancellationToken) =>
        _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), _actor.TenantId, _actor.UserId, action, "Razorpay", null, null, value, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken);

    private static RazorpaySettingView View(RazorpayEnvironmentSetting setting) =>
        new(setting.Environment, setting.Enabled, setting.IsCheckoutEnvironment, setting.KeyId is not null && setting.ProtectedKeySecret is not null && setting.ProtectedWebhookSecret is not null, setting.KeyId, setting.ProtectedKeySecret is not null, setting.ProtectedWebhookSecret is not null, setting.Currency, setting.LastConnectionSucceeded, setting.LastConnectionAt, setting.LastConnectionMessage, setting.LastWebhookAt);
}
