using System.Globalization;
using LifeFitAI.Domain.Platform;

namespace LifeFitAI.Application.Platform;

public static class RazorpayPlanTerm
{
    private const string Marker = "-every";

    public static string SyncKey(Guid planId, string period, int months, string environment, int version) =>
        period == "Monthly"
            ? $"gv-{planId:N}-{period}{Marker}{months}m-{environment}-v{version}"
            : $"gv-{planId:N}-{period}-{environment}-v{version}";

    public static int Months(RazorpayPlanMapping mapping)
    {
        if (mapping.BillingPeriod == "Yearly")
        {
            return 12;
        }

        var start = mapping.SyncKey.IndexOf(Marker, StringComparison.Ordinal);
        if (start < 0)
        {
            return 1;
        }

        start += Marker.Length;
        var end = mapping.SyncKey.IndexOf('m', start);
        return end > start && int.TryParse(mapping.SyncKey.AsSpan(start, end - start), NumberStyles.None, CultureInfo.InvariantCulture, out var months) && months > 0
            ? months
            : 1;
    }
}
