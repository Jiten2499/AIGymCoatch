using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Identity;

public sealed class PlanDefinition : BaseEntity
{
    private PlanDefinition()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string AppliesTo { get; private set; } = "Any";

    public PlanStatus Status { get; private set; }

    public int SortOrder { get; private set; }

    public int BaseCapacity { get; private set; }

    public bool ShowInGrowFit { get; private set; }

    public string? DisplayName { get; private set; }

    public string? ShortDescription { get; private set; }

    public string? BadgeText { get; private set; }

    public bool HighlightRecommended { get; private set; }

    public string PurchaseType { get; private set; } = "Free";

    public string? GooglePlayProductId { get; private set; }

    public string? GooglePlayBasePlanId { get; private set; }

    public int? ValidityDays { get; private set; }

    public decimal? Price { get; private set; }

    public string? Currency { get; private set; }

    public bool IsConsumable { get; private set; }

    public bool ShowOnWebsite { get; private set; }

    public decimal? MonthlyPrice { get; private set; }

    public decimal? YearlyPrice { get; private set; }

    public decimal? MonthlyListPrice { get; private set; }

    public decimal? YearlyListPrice { get; private set; }

    public string? PublicCurrency { get; private set; }

    public bool FreeSelfService { get; private set; }

    public static PlanDefinition Create(Guid id, string code, string name, string? description, string appliesTo, int sortOrder, int baseCapacity)
    {
        return new PlanDefinition
        {
            Id = id,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Description = description,
            AppliesTo = appliesTo,
            Status = PlanStatus.Draft,
            SortOrder = sortOrder,
            BaseCapacity = baseCapacity,
        };
    }

    public void Update(string name, string? description, string appliesTo, int sortOrder, int baseCapacity)
    {
        Name = name.Trim();
        Description = description;
        AppliesTo = appliesTo;
        SortOrder = sortOrder;
        BaseCapacity = baseCapacity;
    }

    public void ConfigureCatalogue(bool showInGrowFit, string? displayName, string? shortDescription, string? badgeText, bool highlightRecommended, string purchaseType, string? googlePlayProductId, string? googlePlayBasePlanId, int? validityDays, decimal? price = null, string? currency = null, bool isConsumable = false)
    {
        var personal = string.Equals(AppliesTo, "Personal", StringComparison.Ordinal);
        ShowInGrowFit = personal && showInGrowFit;
        DisplayName = personal && !string.IsNullOrWhiteSpace(displayName) ? displayName.Trim() : null;
        ShortDescription = personal && !string.IsNullOrWhiteSpace(shortDescription) ? shortDescription.Trim() : null;
        BadgeText = !string.IsNullOrWhiteSpace(badgeText) ? badgeText.Trim() : null;
        HighlightRecommended = highlightRecommended;
        PurchaseType = personal && purchaseType is "OneTime" or "Subscription" ? purchaseType : "Free";
        GooglePlayProductId = PurchaseType == "Free" || string.IsNullOrWhiteSpace(googlePlayProductId) ? null : googlePlayProductId.Trim();
        GooglePlayBasePlanId = PurchaseType == "Subscription" && !string.IsNullOrWhiteSpace(googlePlayBasePlanId) ? googlePlayBasePlanId.Trim() : null;
        ValidityDays = validityDays is > 0 ? validityDays : null;
        IsConsumable = personal && PurchaseType == "OneTime" && isConsumable;
        if (personal && PurchaseType != "Free" && price is >= 0 && !string.IsNullOrWhiteSpace(currency) && currency.Trim().Length == 3)
        {
            Price = price;
            Currency = currency.Trim().ToUpperInvariant();
        }
        else
        {
            Price = null;
            Currency = null;
        }
    }

    public void ConfigureBusinessOffer(bool showOnWebsite, decimal? monthlyPrice, decimal? yearlyPrice, string? currency, bool freeSelfService, decimal? monthlyListPrice = null, decimal? yearlyListPrice = null)
    {
        if (string.Equals(AppliesTo, "Personal", StringComparison.Ordinal))
        {
            ShowOnWebsite = false;
            MonthlyPrice = null;
            YearlyPrice = null;
            MonthlyListPrice = null;
            YearlyListPrice = null;
            PublicCurrency = null;
            FreeSelfService = false;
            return;
        }

        MonthlyPrice = monthlyPrice is >= 0 ? monthlyPrice : null;
        YearlyPrice = yearlyPrice is >= 0 ? yearlyPrice : null;
        MonthlyListPrice = ListPrice(monthlyListPrice, MonthlyPrice);
        YearlyListPrice = ListPrice(yearlyListPrice, YearlyPrice);
        var priced = MonthlyPrice is > 0 || YearlyPrice is > 0;
        PublicCurrency = priced && !string.IsNullOrWhiteSpace(currency) && currency.Trim().Length == 3
            ? currency.Trim().ToUpperInvariant()
            : null;
        FreeSelfService = freeSelfService && !priced;
        ShowOnWebsite = showOnWebsite;
    }

    public static int? DiscountPercent(decimal? listPrice, decimal? price) =>
        listPrice is decimal list && price is decimal paid && paid > 0 && list > paid
            ? (int)decimal.Round((list - paid) / list * 100m, 0, MidpointRounding.AwayFromZero)
            : null;

    private static decimal? ListPrice(decimal? listPrice, decimal? price) =>
        listPrice is > 0 && price is > 0 && listPrice > price ? listPrice : null;

    public bool Activate()
    {
        if (Status == PlanStatus.Retired)
        {
            return false;
        }

        Status = PlanStatus.Active;
        return true;
    }

    public bool Deactivate()
    {
        if (Status != PlanStatus.Active)
        {
            return false;
        }

        Status = PlanStatus.Inactive;
        return true;
    }

    public void Retire() => Status = PlanStatus.Retired;

    public bool Delete(DateTime utcNow)
    {
        if (Status is not (PlanStatus.Inactive or PlanStatus.Draft or PlanStatus.Retired))
        {
            return false;
        }

        SoftDelete(utcNow);
        return true;
    }
}

public sealed class FeatureDefinition : BaseEntity
{
    private FeatureDefinition()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string Category { get; private set; } = "General";

    public bool IsActive { get; private set; }

    public FeatureScope Scope { get; private set; }

    public bool ConsumesLicense { get; private set; }

    public static FeatureDefinition Create(Guid id, string code, string name, string? description, string category, FeatureScope scope, bool consumesLicense)
    {
        return new FeatureDefinition
        {
            Id = id,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Description = description,
            Category = category,
            IsActive = true,
            Scope = scope,
            ConsumesLicense = consumesLicense,
        };
    }

    public void Update(string name, string? description, string category, bool isActive, FeatureScope scope, bool consumesLicense)
    {
        Name = name.Trim();
        Description = description;
        Category = category;
        IsActive = isActive;
        Scope = scope;
        ConsumesLicense = consumesLicense;
    }
}

public sealed class PlanFeature
{
    private PlanFeature()
    {
    }

    public Guid Id { get; private set; }

    public Guid PlanId { get; private set; }

    public string FeatureCode { get; private set; } = string.Empty;

    public bool Enabled { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public static PlanFeature Create(Guid id, Guid planId, string featureCode, bool enabled, DateTime utcNow) =>
        new()
        {
            Id = id,
            PlanId = planId,
            FeatureCode = featureCode,
            Enabled = enabled,
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
        };

    public void SetEnabled(bool enabled, DateTime utcNow)
    {
        Enabled = enabled;
        UpdatedAt = utcNow;
    }
}
