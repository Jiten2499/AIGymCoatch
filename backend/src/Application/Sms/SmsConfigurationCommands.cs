using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Sms;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Sms;

public sealed record GetSmsConfigurationQuery : IRequest<Result<SmsConfigurationResponse>>;

public sealed record SaveSmsConfigurationCommand(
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
    SmsTemplateMappingInput Test) : IRequest<Result<SmsConfigurationResponse>>;

public sealed class SaveSmsConfigurationCommandValidator : AbstractValidator<SaveSmsConfigurationCommand>
{
    public SaveSmsConfigurationCommandValidator()
    {
        RuleFor(command => command.SenderId).MaximumLength(32);
        RuleFor(command => command.DltEntityId).MaximumLength(64);
        RuleFor(command => command.BaseUrl).NotEmpty().MaximumLength(255);
        RuleFor(command => command.DefaultCountryCode).NotEmpty().MaximumLength(8);
        RuleFor(command => command.AllowedCountryCodes).MaximumLength(64);
        RuleFor(command => command.RequestTimeoutSeconds).InclusiveBetween(5, 60);
        RuleFor(command => command.MaxDeliveryAttempts).InclusiveBetween(1, 20);
        RuleFor(command => command.RetryBaseDelaySeconds).InclusiveBetween(5, 3600);
        RuleFor(command => command.AuthKey).MaximumLength(500);
        RuleFor(command => command.Otp.FlowId).MaximumLength(120);
        RuleFor(command => command.PasswordReset.FlowId).MaximumLength(120);
        RuleFor(command => command.MembershipActivated.FlowId).MaximumLength(120);
        RuleFor(command => command.PaymentConfirmation.FlowId).MaximumLength(120);
        RuleFor(command => command.MembershipExpiry.FlowId).MaximumLength(120);
        RuleFor(command => command.AppointmentReminder.FlowId).MaximumLength(120);
        RuleFor(command => command.Test.FlowId).MaximumLength(120);
    }
}

public sealed record SetSmsProviderEnabledCommand(bool IsEnabled) : IRequest<Result<SmsConfigurationResponse>>;

public sealed record SendConfiguredTestSmsCommand(string RecipientPhone, string TemplateCode, IReadOnlyDictionary<string, string>? Variables)
    : IRequest<Result<SmsTestResponse>>;

public sealed class SendConfiguredTestSmsCommandValidator : AbstractValidator<SendConfiguredTestSmsCommand>
{
    public SendConfiguredTestSmsCommandValidator()
    {
        RuleFor(command => command.RecipientPhone).NotEmpty().MaximumLength(20);
        RuleFor(command => command.TemplateCode).NotEmpty().MaximumLength(64);
    }
}

public sealed class SmsConfigurationHandler :
    IRequestHandler<GetSmsConfigurationQuery, Result<SmsConfigurationResponse>>,
    IRequestHandler<SaveSmsConfigurationCommand, Result<SmsConfigurationResponse>>,
    IRequestHandler<SetSmsProviderEnabledCommand, Result<SmsConfigurationResponse>>,
    IRequestHandler<SendConfiguredTestSmsCommand, Result<SmsTestResponse>>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly ISmsConfigStore _store;
    private readonly ISmsConfigCache _cache;
    private readonly ISmsSecretProtector _secrets;
    private readonly ITransactionalSmsPublisher _publisher;
    private readonly IPhoneNumberNormalizer _phones;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;
    private readonly IUserAccountRepository _users;

    public SmsConfigurationHandler(
        ICurrentActor actor,
        IRoleRepository roles,
        IPermissionService permissions,
        ISmsConfigStore store,
        ISmsConfigCache cache,
        ISmsSecretProtector secrets,
        ITransactionalSmsPublisher publisher,
        IPhoneNumberNormalizer phones,
        IAuditLogRepository audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IClientContext client,
        IUserAccountRepository users)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _store = store;
        _cache = cache;
        _secrets = secrets;
        _publisher = publisher;
        _phones = phones;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
        _users = users;
    }

    public async Task<Result<SmsConfigurationResponse>> Handle(GetSmsConfigurationQuery request, CancellationToken cancellationToken)
    {
        if (await PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<SmsConfigurationResponse>(denied.Error);
        }

        var configuration = await _store.GetActiveAsync(cancellationToken).ConfigureAwait(false)
            ?? SmsProviderConfiguration.CreateDefaults(Guid.Empty);
        return Result.Success(await MapAsync(configuration, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<SmsConfigurationResponse>> Handle(SaveSmsConfigurationCommand request, CancellationToken cancellationToken)
    {
        if (await PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<SmsConfigurationResponse>(denied.Error);
        }

        if (!IsAllowedBaseUrl(request.BaseUrl))
        {
            return Result.Failure<SmsConfigurationResponse>(SmsConfigErrors.InvalidBaseUrl);
        }

        var configuration = await _store.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        var created = false;
        if (configuration is null || configuration.Id == Guid.Empty)
        {
            configuration = SmsProviderConfiguration.CreateDefaults(Guid.NewGuid());
            created = true;
        }

        if (request.IsEnabled && string.IsNullOrWhiteSpace(request.AuthKey) && !configuration.HasAuthKey)
        {
            return Result.Failure<SmsConfigurationResponse>(SmsConfigErrors.SecretRequired);
        }

        if (request.IsEnabled
            && (string.IsNullOrWhiteSpace(request.SenderId) || string.IsNullOrWhiteSpace(request.DltEntityId)))
        {
            return Result.Failure<SmsConfigurationResponse>(SmsErrors.DltConfigurationMissing);
        }

        configuration.Update(
            request.SenderId,
            request.DltEntityId,
            request.BaseUrl,
            request.DefaultCountryCode,
            request.AllowedCountryCodes,
            request.RequestTimeoutSeconds,
            request.MaxDeliveryAttempts,
            request.RetryBaseDelaySeconds,
            request.IsEnabled,
            request.Otp.FlowId,
            request.PasswordReset.FlowId,
            request.MembershipActivated.FlowId,
            request.PaymentConfirmation.FlowId,
            request.MembershipExpiry.FlowId,
            request.AppointmentReminder.FlowId,
            request.Test.FlowId,
            request.Otp.Enabled,
            request.PasswordReset.Enabled,
            request.MembershipActivated.Enabled,
            request.PaymentConfirmation.Enabled,
            request.MembershipExpiry.Enabled,
            request.AppointmentReminder.Enabled,
            request.Test.Enabled);

        var authKeyReplaced = false;
        if (!string.IsNullOrWhiteSpace(request.AuthKey))
        {
            configuration.ReplaceAuthKey(_secrets.Protect(request.AuthKey.Trim()));
            authKeyReplaced = true;
        }

        configuration.Activate();
        if (created)
        {
            await _store.AddAsync(configuration, cancellationToken).ConfigureAwait(false);
        }

        await _store.ClearOtherActiveAsync(configuration.Id, cancellationToken).ConfigureAwait(false);
        if (_actor.UserId is Guid actorId)
        {
            await _audit.AddAsync(
                AuditLog.Create(
                    Guid.NewGuid(),
                    PlatformConstants.PlatformTenantId,
                    actorId,
                    "SmsConfigurationSaved",
                    "SmsProviderConfiguration",
                    configuration.Id,
                    null,
                    $"enabled={configuration.IsEnabled};authKeyReplaced={authKeyReplaced};senderConfigured={!string.IsNullOrWhiteSpace(configuration.SenderId)}",
                    _client.IpAddress,
                    _client.UserAgent,
                    _clock.UtcNow),
                cancellationToken).ConfigureAwait(false);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _cache.Invalidate();
        return Result.Success(await MapAsync(configuration, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<SmsConfigurationResponse>> Handle(SetSmsProviderEnabledCommand request, CancellationToken cancellationToken)
    {
        if (await PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<SmsConfigurationResponse>(denied.Error);
        }

        var configuration = await _store.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        if (configuration is null)
        {
            return Result.Failure<SmsConfigurationResponse>(SmsConfigErrors.NotFound);
        }

        if (request.IsEnabled && !configuration.HasAuthKey)
        {
            return Result.Failure<SmsConfigurationResponse>(SmsConfigErrors.SecretRequired);
        }

        configuration.SetEnabled(request.IsEnabled);
        if (_actor.UserId is Guid actorId)
        {
            await _audit.AddAsync(
                AuditLog.Create(
                    Guid.NewGuid(),
                    PlatformConstants.PlatformTenantId,
                    actorId,
                    request.IsEnabled ? "SmsConfigurationEnabled" : "SmsConfigurationDisabled",
                    "SmsProviderConfiguration",
                    configuration.Id,
                    null,
                    null,
                    _client.IpAddress,
                    _client.UserAgent,
                    _clock.UtcNow),
                cancellationToken).ConfigureAwait(false);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _cache.Invalidate();
        return Result.Success(await MapAsync(configuration, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<SmsTestResponse>> Handle(SendConfiguredTestSmsCommand request, CancellationToken cancellationToken)
    {
        if (await PlatformAccess.RequireSuperAdminAsync(_actor, _roles, _permissions, cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<SmsTestResponse>(denied.Error);
        }

        var configuration = await _store.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        if (configuration is null || !configuration.IsEnabled)
        {
            return Result.Failure<SmsTestResponse>(SmsErrors.Disabled);
        }

        if (configuration.ResolveTemplateId(request.TemplateCode) is null)
        {
            return Result.Failure<SmsTestResponse>(SmsConfigErrors.TemplateRequired);
        }

        var variables = request.Variables is null
            ? new Dictionary<string, string> { ["VAR1"] = "Test", ["VAR2"] = "GrowFit" }
            : request.Variables.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        var result = await _publisher.QueueAsync(
            request.TemplateCode,
            request.RecipientPhone,
            variables,
            PlatformConstants.PlatformTenantId,
            null,
            _actor.UserId,
            SmsClassificationsApp.Test,
            $"sms:admin-test:{Guid.NewGuid():N}",
            null,
            cancellationToken).ConfigureAwait(false);

        var now = _clock.UtcNow;
        var masked = _phones.TryNormalize(request.RecipientPhone, configuration.DefaultCountryCode, out var e164)
            ? _phones.Mask(e164)
            : "****";

        if (result.Succeeded)
        {
            configuration.RecordTest(true, "Test SMS queued for provider submission.", now);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _cache.Invalidate();
            return Result.Success(new SmsTestResponse(true, "Submitted", "Test SMS submitted successfully.", masked, result.ProviderMessageId, now, result.DeliveryLogId));
        }

        configuration.RecordTest(false, result.FailureReason ?? "Test SMS failed.", now);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _cache.Invalidate();
        return Result.Failure<SmsTestResponse>(new Error(result.FailureCode ?? SmsErrors.SubmissionFailed.Code, result.FailureReason ?? "Unable to send test SMS."));
    }

    private async Task<SmsConfigurationResponse> MapAsync(SmsProviderConfiguration configuration, CancellationToken cancellationToken)
    {
        string? updatedByName = null;
        if (configuration.UpdatedBy is Guid userId)
        {
            var user = await _users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
            updatedByName = user?.Email;
        }

        var status = !configuration.HasAuthKey && configuration.Id == Guid.Empty
            ? "Not configured"
            : !configuration.HasAuthKey || string.IsNullOrWhiteSpace(configuration.SenderId) || string.IsNullOrWhiteSpace(configuration.DltEntityId)
                ? "Not configured"
                : configuration.HealthStatus == "Failed"
                    ? "Configuration error"
                    : configuration.IsEnabled
                        ? "Active"
                        : "Disabled";

        return new SmsConfigurationResponse(
            configuration.Id == Guid.Empty ? null : configuration.Id,
            configuration.Provider,
            configuration.DisplayName,
            configuration.IsEnabled,
            configuration.IsActive,
            configuration.HasAuthKey,
            configuration.HasAuthKey ? "••••••••••••" : string.Empty,
            configuration.SenderId,
            configuration.DltEntityId,
            configuration.BaseUrl,
            configuration.DefaultCountryCode,
            configuration.AllowedCountryCodes,
            configuration.RequestTimeoutSeconds,
            configuration.MaxDeliveryAttempts,
            configuration.RetryBaseDelaySeconds,
            [
                new(SmsTemplateCodes.Otp, "OTP", configuration.TemplateOtp, configuration.TemplateOtpEnabled, "Phone verification / login OTP"),
                new(SmsTemplateCodes.PasswordReset, "Password Reset", configuration.TemplatePasswordReset, configuration.TemplatePasswordResetEnabled, "Password reset verification"),
                new(SmsTemplateCodes.MembershipActivated, "Membership Activated", configuration.TemplateMembershipActivated, configuration.TemplateMembershipActivatedEnabled, "Membership activation"),
                new(SmsTemplateCodes.PaymentConfirmation, "Payment Confirmation", configuration.TemplatePaymentConfirmation, configuration.TemplatePaymentConfirmationEnabled, "Payment confirmation"),
                new(SmsTemplateCodes.MembershipExpiry, "Membership Expiry", configuration.TemplateMembershipExpiry, configuration.TemplateMembershipExpiryEnabled, "Membership expiry reminder"),
                new(SmsTemplateCodes.AppointmentReminder, "Appointment Reminder", configuration.TemplateAppointmentReminder, configuration.TemplateAppointmentReminderEnabled, "Appointment reminder"),
                new(SmsTemplateCodes.Test, "Test", configuration.TemplateTest, configuration.TemplateTestEnabled, "Admin test SMS"),
            ],
            status,
            configuration.HealthStatus,
            configuration.LastTestedAt,
            configuration.LastTestStatus,
            configuration.LastTestMessage,
            configuration.LastSmsSentAt,
            configuration.LastSmsStatus,
            configuration.ConfigVersion,
            configuration.Id == Guid.Empty ? null : configuration.UpdatedAt,
            updatedByName);
    }

    private static bool IsAllowedBaseUrl(string baseUrl) =>
        Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && string.Equals(uri.Host, "control.msg91.com", StringComparison.OrdinalIgnoreCase);
}
