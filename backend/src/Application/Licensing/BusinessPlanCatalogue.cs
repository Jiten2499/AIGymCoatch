using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Licensing;

public sealed record PublicBusinessPlan(
    Guid Id,
    string Name,
    string? Description,
    int Seats,
    int? ValidityDays,
    string? Duration,
    bool Recommended,
    string? BadgeText,
    IReadOnlyList<string> Features,
    string Availability,
    string? Currency,
    decimal? MonthlyPrice,
    decimal? YearlyPrice,
    IReadOnlyList<string> Periods,
    int TermMonths = 1,
    decimal? TermPrice = null,
    decimal? MonthlyListPrice = null,
    decimal? YearlyListPrice = null,
    int? MonthlyDiscountPercent = null,
    int? YearlyDiscountPercent = null);

public sealed record ListPublicBusinessPlansQuery : IRequest<IReadOnlyList<PublicBusinessPlan>>;

public static class BusinessPlanLabels
{
    public static string Feature(string code, string? name)
    {
        if (!string.IsNullOrWhiteSpace(name) && name.Any(char.IsLower) && !name.Contains('_'))
        {
            return name.Trim();
        }

        return string.Join(' ', code.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(Word));
    }

    public static string? Duration(int? validityDays)
    {
        if (validityDays is not int days || days <= 0)
        {
            return null;
        }

        return days switch
        {
            7 => "1 week",
            14 => "2 weeks",
            30 or 31 => "1 month",
            90 or 91 or 92 => "3 months",
            180 or 182 or 183 => "6 months",
            365 or 366 => "1 year",
            730 or 731 => "2 years",
            _ when days % 365 == 0 => $"{days / 365} years",
            _ when days % 30 == 0 => $"{days / 30} months",
            _ => $"{days} days",
        };
    }

    public static int TermMonths(int? validityDays) => validityDays switch
    {
        null or <= 0 or 30 or 31 => 1,
        >= 90 and <= 92 => 3,
        >= 180 and <= 183 => 6,
        365 or 366 => 12,
        730 or 731 => 24,
        int days when days % 365 == 0 => days / 365 * 12,
        int days when days % 30 == 0 => days / 30,
        _ => 1,
    };

    public static decimal? MonthlyTermPrice(Domain.Identity.PlanDefinition plan) =>
        plan.MonthlyPrice is decimal price ? price * TermMonths(plan.ValidityDays) : null;

    public static string TermLabel(int months) => months switch
    {
        <= 1 => "1 month",
        12 => "1 year",
        _ when months % 12 == 0 => $"{months / 12} years",
        _ => $"{months} months",
    };

    public static Error? OfferError(string appliesTo, decimal? monthlyPrice, decimal? yearlyPrice, string? currency, decimal? monthlyListPrice = null, decimal? yearlyListPrice = null)
    {
        if (appliesTo == "Personal")
        {
            return null;
        }

        if (monthlyPrice is < 0 || yearlyPrice is < 0 || monthlyListPrice is < 0 || yearlyListPrice is < 0)
        {
            return new Error("license.price_invalid", "Plan prices cannot be negative.");
        }

        if (ListPriceError(monthlyListPrice, monthlyPrice) is Error monthlyError)
        {
            return monthlyError;
        }

        if (ListPriceError(yearlyListPrice, yearlyPrice) is Error yearlyError)
        {
            return yearlyError;
        }

        if ((monthlyPrice is > 0 || yearlyPrice is > 0) && (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3))
        {
            return new Error("license.currency_invalid", "A 3-letter currency is required when a public price is set.");
        }

        return null;
    }

    private static Error? ListPriceError(decimal? listPrice, decimal? price)
    {
        if (listPrice is not > 0)
        {
            return null;
        }

        if (price is not > 0)
        {
            return new Error("license.list_price_invalid", "Set the price customers pay before adding an actual price.");
        }

        return listPrice < price ? new Error("license.list_price_invalid", "The actual price cannot be lower than the price after discount.") : null;
    }

    public static string Availability(Domain.Identity.PlanDefinition plan)
    {
        if (!plan.ShowOnWebsite || plan.Status != Domain.Identity.PlanStatus.Active)
        {
            return "NotAvailable";
        }

        if (plan.FreeSelfService && plan.MonthlyPrice is not > 0 && plan.YearlyPrice is not > 0)
        {
            return "Free";
        }

        return plan.MonthlyPrice is > 0 || plan.YearlyPrice is > 0 ? "Available" : "ContactSales";
    }

    public static IReadOnlyList<string> Periods(Domain.Identity.PlanDefinition plan)
    {
        if (Availability(plan) == "Free")
        {
            return ["Free"];
        }

        var periods = new List<string>();
        if (plan.MonthlyPrice is > 0)
        {
            periods.Add("Monthly");
        }

        if (plan.YearlyPrice is > 0)
        {
            periods.Add("Yearly");
        }

        return periods;
    }

    private static string Word(string word) =>
        word.Equals("AI", StringComparison.OrdinalIgnoreCase)
            ? "AI"
            : word.Length <= 1
                ? word.ToUpperInvariant()
                : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();
}

public sealed class ListPublicBusinessPlansHandler : IRequestHandler<ListPublicBusinessPlansQuery, IReadOnlyList<PublicBusinessPlan>>
{
    private readonly ILicenseAdminStore _store;

    public ListPublicBusinessPlansHandler(ILicenseAdminStore store) => _store = store;

    public Task<IReadOnlyList<PublicBusinessPlan>> Handle(ListPublicBusinessPlansQuery request, CancellationToken cancellationToken) =>
        _store.ListPublicBusinessPlansAsync(cancellationToken);
}
