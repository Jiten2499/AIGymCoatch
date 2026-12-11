using System.Text.Json;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Application.Platform.SystemJobs;
using LifeFitAI.Application.Sms;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Infrastructure.Platform;

public static class MembershipExpiryDelivery
{
    public static async Task ApplyAsync(IServiceProvider services, OutboxMessage message, DateTime utcNow, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Deserialize<MembershipExpiryPayload>(message.Payload);
        if (payload is null)
        {
            message.Fail("The expiry reminder payload could not be read.");
            return;
        }

        var features = services.GetRequiredService<IFeatureFlagService>();
        if (!await features.IsEnabledAsync(payload.TenantId, FeatureCodes.GymCommunications, cancellationToken).ConfigureAwait(false))
        {
            message.Cancel(utcNow);
            return;
        }

        if (payload.NotificationId is Guid)
        {
            message.MarkDispatched(message.Payload, utcNow);
            return;
        }

        var notification = Notification.Create(Guid.NewGuid(), payload.UserId, payload.TenantId, NotificationType.MembershipReminder, payload.Title, payload.Message, utcNow);
        notification.Bind("GymMembership", payload.MembershipId, $"membership.expiry:{payload.MembershipId:D}:{payload.ReminderType}");
        services.GetRequiredService<ApplicationDbContext>().Notifications.Add(notification);

        try
        {
            var sms = services.GetService<IMembershipLifecycleSms>();
            if (sms is not null)
            {
                await sms.NotifyMembershipExpiryAsync(
                    payload.TenantId,
                    payload.UserId,
                    payload.MembershipId,
                    payload.ExpiryDate,
                    payload.ReminderType,
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("MembershipExpiryDelivery")
                .LogWarning(exception, "Membership expiry SMS was not queued for membership {MembershipId}", payload.MembershipId);
        }

        message.MarkDispatched(JsonSerializer.Serialize(payload with { NotificationId = notification.Id }), utcNow);
    }
}
