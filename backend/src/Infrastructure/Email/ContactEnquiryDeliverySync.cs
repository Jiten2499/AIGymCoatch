using LifeFitAI.Application.Email;
using LifeFitAI.Domain.Email;
using LifeFitAI.Domain.Platform;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Email;

public static class ContactEnquiryDeliverySync
{
    public static async Task ApplyAsync(ApplicationDbContext db, EmailDeliveryLog log, DateTime utcNow, CancellationToken cancellationToken)
    {
        if (log.TemplateKey != EmailTemplateKeys.ContactNotification)
        {
            return;
        }

        var enquiry = await db.Set<ContactEnquiry>().FirstOrDefaultAsync(item => item.NotificationDeliveryLogId == log.Id, cancellationToken).ConfigureAwait(false);
        if (enquiry is null)
        {
            return;
        }

        if (log.Status is EmailDeliveryStatuses.Accepted or EmailDeliveryStatuses.Delivered)
        {
            enquiry.MarkNotificationSent(log.SentAt ?? utcNow);
        }
        else if (log.Status == EmailDeliveryStatuses.Failed)
        {
            enquiry.MarkNotificationFailed();
        }
    }
}
