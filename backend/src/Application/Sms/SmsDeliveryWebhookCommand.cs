using System.Text.Json;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Sms;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Application.Sms;

public sealed record ProcessSmsDeliveryWebhookCommand(string RawBody, string? AuthHeader) : IRequest<Result>;

/// <summary>
/// MSG91 delivery callbacks are matched by provider message id.
/// Configure the callback URL in MSG91 and set Sms:Msg91:WebhookAuthToken when the account supports a shared secret.
/// </summary>
public sealed class ProcessSmsDeliveryWebhookCommandHandler : IRequestHandler<ProcessSmsDeliveryWebhookCommand, Result>
{
    private readonly ISmsDeliveryStore _logs;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IOptions<SmsOptions> _options;
    private readonly ILogger<ProcessSmsDeliveryWebhookCommandHandler> _logger;

    public ProcessSmsDeliveryWebhookCommandHandler(
        ISmsDeliveryStore logs,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptions<SmsOptions> options,
        ILogger<ProcessSmsDeliveryWebhookCommandHandler> logger)
    {
        _logs = logs;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessSmsDeliveryWebhookCommand request, CancellationToken cancellationToken)
    {
        var expected = _options.Value.Msg91.WebhookAuthToken;
        if (!string.IsNullOrWhiteSpace(expected)
            && !string.Equals(expected, request.AuthHeader, StringComparison.Ordinal))
        {
            return Result.Failure(new Error("sms.webhook_unauthorized", "Webhook authentication failed."));
        }

        if (string.IsNullOrWhiteSpace(request.RawBody))
        {
            return Result.Success();
        }

        try
        {
            using var document = JsonDocument.Parse(request.RawBody);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in root.EnumerateArray())
                {
                    await ApplyAsync(item, cancellationToken).ConfigureAwait(false);
                }
            }
            else
            {
                await ApplyAsync(root, cancellationToken).ConfigureAwait(false);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (JsonException)
        {
            _logger.LogWarning("SMS webhook payload was not valid JSON");
            return Result.Success();
        }
    }

    private async Task ApplyAsync(JsonElement element, CancellationToken cancellationToken)
    {
        var messageId = GetString(element, "requestId")
            ?? GetString(element, "request_id")
            ?? GetString(element, "messageId")
            ?? GetString(element, "message_id")
            ?? GetString(element, "reqId");

        if (string.IsNullOrWhiteSpace(messageId))
        {
            return;
        }

        var log = await _logs.FindByProviderMessageIdAsync(messageId, cancellationToken).ConfigureAwait(false);
        if (log is null)
        {
            return;
        }

        if (log.Status is SmsDeliveryStatuses.Delivered or SmsDeliveryStatuses.Failed or SmsDeliveryStatuses.Rejected)
        {
            return;
        }

        var status = (GetString(element, "status") ?? GetString(element, "desc") ?? GetString(element, "deliveryStatus") ?? string.Empty)
            .Trim()
            .ToLowerInvariant();

        var now = _clock.UtcNow;
        if (status is "delivered" or "success" or "delivrd")
        {
            log.MarkDelivered(now);
            return;
        }

        if (status is "failed" or "undelivered" or "expired" or "rejected" or "bounce" or "failed_dnd")
        {
            log.MarkFailed(SmsErrors.DeliveryFailed.Code, "Provider reported delivery failure.", now);
        }
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
