using System.Globalization;
using System.Text.Json;
using FluentValidation;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed record ReceiveRazorpayWebhookCommand(string Environment, string? EventId, string? Signature, string Body) : IRequest<Result>;

public sealed record ProcessRazorpayWebhooksCommand : IRequest<Result>;

public sealed class ReceiveRazorpayWebhookValidator : AbstractValidator<ReceiveRazorpayWebhookCommand>
{
    public ReceiveRazorpayWebhookValidator() => RuleFor(command => command.Body).NotEmpty();
}

public sealed class RazorpayWebhookHandler :
    IRequestHandler<ReceiveRazorpayWebhookCommand, Result>,
    IRequestHandler<ProcessRazorpayWebhooksCommand, Result>
{
    private readonly IRazorpayStore _store;
    private readonly IRazorpaySecretProtector _secrets;
    private readonly ITenantSignupStore _signups;
    private readonly ISender _sender;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public RazorpayWebhookHandler(IRazorpayStore store, IRazorpaySecretProtector secrets, ITenantSignupStore signups, ISender sender, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _store = store;
        _secrets = secrets;
        _signups = signups;
        _sender = sender;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result> Handle(ReceiveRazorpayWebhookCommand request, CancellationToken cancellationToken)
    {
        var environment = request.Environment.Equals("live", StringComparison.OrdinalIgnoreCase) ? RazorpayEnvironmentSetting.Live : request.Environment.Equals("test", StringComparison.OrdinalIgnoreCase) ? RazorpayEnvironmentSetting.Test : null;
        var setting = environment is null ? null : await _store.SettingAsync(environment, cancellationToken).ConfigureAwait(false);
        var secret = setting?.ProtectedWebhookSecret is string protectedSecret ? _secrets.Unprotect(protectedSecret) : null;
        if (environment is null || string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(request.EventId) || !RazorpaySignatures.Matches(secret, request.Body, request.Signature))
        {
            return Result.Failure(SignupErrors.PaymentNotVerified);
        }

        if (await _store.EventExistsAsync(environment, request.EventId, cancellationToken).ConfigureAwait(false))
        {
            return Result.Success();
        }

        var eventType = "unknown";
        try
        {
            using var document = JsonDocument.Parse(request.Body);
            if (document.RootElement.TryGetProperty("event", out var name))
            {
                eventType = name.GetString() ?? eventType;
            }
        }
        catch (JsonException)
        {
            return Result.Failure(SignupErrors.PaymentNotVerified);
        }

        await _store.AddEventAsync(RazorpayWebhookEvent.Receive(Guid.NewGuid(), request.EventId, environment, eventType, request.Body, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        setting!.RecordWebhook(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result> Handle(ProcessRazorpayWebhooksCommand request, CancellationToken cancellationToken)
    {
        foreach (var webhook in await _store.PendingEventsAsync(20, cancellationToken).ConfigureAwait(false))
        {
            try
            {
                await ApplyAsync(webhook, cancellationToken).ConfigureAwait(false);
                webhook.Processed(_clock.UtcNow);
            }
            catch (Exception exception)
            {
                webhook.Failed(exception.Message, _clock.UtcNow);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task ApplyAsync(RazorpayWebhookEvent webhook, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(webhook.Payload);
        var payload = document.RootElement.GetProperty("payload");
        var subscriptionId = Read(payload, "subscription", "id");
        if (string.IsNullOrWhiteSpace(subscriptionId) && RazorpayOrders.IsOrder(Read(payload, "payment", "order_id")))
        {
            subscriptionId = Read(payload, "payment", "order_id");
        }

        if (string.IsNullOrWhiteSpace(subscriptionId) && RazorpayOrders.IsOrder(Read(payload, "order", "id")))
        {
            subscriptionId = Read(payload, "order", "id");
        }

        if (string.IsNullOrWhiteSpace(subscriptionId))
        {
            return;
        }

        var local = await _store.SubscriptionByRemoteAsync(webhook.Environment, subscriptionId, cancellationToken).ConfigureAwait(false);
        if (local is null)
        {
            return;
        }

        var oneTime = RazorpayOrders.IsOrder(local.RazorpaySubscriptionId);
        var next = oneTime ? OneTimeState(webhook.EventType) : RazorpaySubscriptionState.FromEvent(webhook.EventType);
        if (next.Length > 0 && RazorpaySubscriptionState.CanMove(local.Status, next))
        {
            local.Move(next, Unix(Read(payload, "subscription", "charge_at")), Unix(Read(payload, "subscription", "current_start")), Unix(Read(payload, "subscription", "current_end")), _clock.UtcNow);
        }

        var paymentId = Read(payload, "payment", "id");
        if (!string.IsNullOrWhiteSpace(paymentId) && !await _store.PaymentExistsAsync(webhook.Environment, paymentId, cancellationToken).ConfigureAwait(false))
        {
            var amountMinor = Read(payload, "payment", "amount");
            var amount = int.TryParse(amountMinor, out var minor) ? minor / 100m : local.PriceSnapshot;
            var status = Read(payload, "payment", "status") ?? webhook.EventType;
            local.NotePayment(paymentId, status, _clock.UtcNow);
            await _store.AddPaymentAsync(SaasPayment.Record(Guid.NewGuid(), local.Id, local.TenantId, paymentId, amount, Read(payload, "payment", "currency") ?? local.Currency, status, status == "captured" ? _clock.UtcNow : null, Read(payload, "payment", "invoice_id"), Read(payload, "payment", "error_code"), Read(payload, "payment", "error_description"), webhook.Environment), cancellationToken).ConfigureAwait(false);
        }

        var paidAmount = Read(payload, "payment", "amount") ?? Read(payload, "order", "amount");
        var paidCurrency = Read(payload, "payment", "currency") ?? Read(payload, "order", "currency");
        var captured = webhook.EventType is "payment.captured" or "order.paid";
        if (oneTime ? local.Status != "Active" || !captured : !RazorpaySubscriptionState.GrantsAccess(local.Status))
        {
            return;
        }

        var signup = await _signups.FindAsync(local.SignupId, cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return;
        }

        if (signup.Status is TenantSignupStatus.AwaitingPayment or TenantSignupStatus.ProvisioningFailed && signup.PriceSnapshot is not null && signup.CurrencySnapshot is not null)
        {
            if (oneTime && !AmountMatches(paidAmount, signup.PriceSnapshot.Value, signup.CurrencySnapshot, paidCurrency))
            {
                throw new InvalidOperationException("The Razorpay payment amount does not match the signup price.");
            }

            var payment = oneTime
                ? new VerifiedPaymentContext("Razorpay", Read(payload, "payment", "id") ?? local.RazorpaySubscriptionId, signup.PriceSnapshot.Value, signup.CurrencySnapshot, true, false)
                : new VerifiedPaymentContext("Razorpay", local.RazorpaySubscriptionId, signup.PriceSnapshot.Value, signup.CurrencySnapshot, false, true);
            var completed = await _sender.Send(new CompletePaidTenantSignupCommand(signup.Id, payment), cancellationToken).ConfigureAwait(false);
            if (completed.IsFailure)
            {
                throw new InvalidOperationException(completed.Error.Description);
            }
        }

        if (local.TenantId is null && signup.CreatedTenantId is Guid tenantId)
        {
            local.LinkTenant(tenantId, _clock.UtcNow);
        }
    }

    private static string OneTimeState(string eventType) => eventType switch
    {
        "payment.captured" or "order.paid" => "Active",
        "payment.failed" => "Failed",
        _ => string.Empty,
    };

    private static bool AmountMatches(string? amountMinor, decimal price, string currency, string? paidCurrency) =>
        RazorpayMoney.TryMinor(price, currency, out var minor, out var expected)
        && int.TryParse(amountMinor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var paid)
        && paid == minor
        && string.Equals(paidCurrency ?? expected, expected, StringComparison.OrdinalIgnoreCase);

    private static string? Read(JsonElement payload, string container, string property)
    {
        if (!payload.TryGetProperty(container, out var box) || !box.TryGetProperty("entity", out var entity) || !entity.TryGetProperty(property, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    private static DateTime? Unix(string? seconds)
    {
        if (!long.TryParse(seconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value <= 0)
        {
            return null;
        }

        return DateTimeOffset.FromUnixTimeSeconds(value).UtcDateTime;
    }
}
