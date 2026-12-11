using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Gym;

namespace LifeFitAI.Application.Sms;

public interface IMembershipLifecycleSms
{
    Task NotifyMembershipActivatedAsync(
        Guid tenantId,
        MemberProfile member,
        GymMembership membership,
        string? planName,
        string? businessName,
        CancellationToken cancellationToken);

    Task NotifyPaymentConfirmationAsync(
        Guid tenantId,
        MemberProfile member,
        MembershipPayment payment,
        string? businessName,
        CancellationToken cancellationToken);

    Task NotifyMembershipExpiryAsync(
        Guid tenantId,
        Guid userId,
        Guid membershipId,
        DateOnly expiryDate,
        string reminderType,
        CancellationToken cancellationToken);
}

public sealed class MembershipLifecycleSms : IMembershipLifecycleSms
{
    private readonly ITransactionalSmsPublisher _sms;
    private readonly IUserAccountRepository _users;
    private readonly IPeopleRepository _people;
    private readonly IBusinessProfileRepository _businesses;
    private readonly ITenantRepository _tenants;

    public MembershipLifecycleSms(
        ITransactionalSmsPublisher sms,
        IUserAccountRepository users,
        IPeopleRepository people,
        IBusinessProfileRepository businesses,
        ITenantRepository tenants)
    {
        _sms = sms;
        _users = users;
        _people = people;
        _businesses = businesses;
        _tenants = tenants;
    }

    public async Task NotifyMembershipActivatedAsync(
        Guid tenantId,
        MemberProfile member,
        GymMembership membership,
        string? planName,
        string? businessName,
        CancellationToken cancellationToken)
    {
        var phone = await ResolvePhoneAsync(tenantId, member, cancellationToken).ConfigureAwait(false);
        var name = DisplayName(member);
        businessName ??= await ResolveBusinessNameAsync(tenantId, cancellationToken).ConfigureAwait(false);
        await _sms.QueueAsync(
            SmsTemplateCodes.MembershipActivated,
            phone,
            new Dictionary<string, string>
            {
                ["VAR1"] = name,
                ["MemberName"] = name,
                ["VAR2"] = planName ?? "membership",
                ["MembershipName"] = planName ?? "membership",
                ["VAR3"] = businessName ?? "GrowFit",
                ["BusinessName"] = businessName ?? "GrowFit",
            },
            tenantId,
            tenantId,
            member.UserId,
            SmsClassificationsApp.Transactional,
            $"sms:membership.activated:{membership.Id:D}",
            null,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task NotifyPaymentConfirmationAsync(
        Guid tenantId,
        MemberProfile member,
        MembershipPayment payment,
        string? businessName,
        CancellationToken cancellationToken)
    {
        var phone = await ResolvePhoneAsync(tenantId, member, cancellationToken).ConfigureAwait(false);
        var name = DisplayName(member);
        businessName ??= await ResolveBusinessNameAsync(tenantId, cancellationToken).ConfigureAwait(false);
        var amount = $"{payment.Amount:0.##} {payment.Currency}";
        var receipt = string.IsNullOrWhiteSpace(payment.ReferenceNumber)
            ? payment.Id.ToString("N")[..8].ToUpperInvariant()
            : payment.ReferenceNumber!;
        await _sms.QueueAsync(
            SmsTemplateCodes.PaymentConfirmation,
            phone,
            new Dictionary<string, string>
            {
                ["VAR1"] = name,
                ["MemberName"] = name,
                ["VAR2"] = amount,
                ["Amount"] = amount,
                ["VAR3"] = receipt,
                ["ReceiptNumber"] = receipt,
                ["BusinessName"] = businessName ?? "GrowFit",
            },
            tenantId,
            tenantId,
            member.UserId,
            SmsClassificationsApp.Transactional,
            $"sms:payment.confirmation:{payment.Id:D}",
            null,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task NotifyMembershipExpiryAsync(
        Guid tenantId,
        Guid userId,
        Guid membershipId,
        DateOnly expiryDate,
        string reminderType,
        CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        var member = await _people.GetMemberByUserAsync(tenantId, userId, cancellationToken).ConfigureAwait(false);
        var phone = member?.Phone ?? user?.Phone;
        var name = member is null ? "Member" : DisplayName(member);
        var businessName = await ResolveBusinessNameAsync(tenantId, cancellationToken).ConfigureAwait(false);
        var expiry = expiryDate.ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        await _sms.QueueAsync(
            SmsTemplateCodes.MembershipExpiry,
            phone,
            new Dictionary<string, string>
            {
                ["VAR1"] = name,
                ["MemberName"] = name,
                ["VAR2"] = "membership",
                ["MembershipName"] = "membership",
                ["VAR3"] = expiry,
                ["ExpiryDate"] = expiry,
                ["VAR4"] = businessName ?? "GrowFit",
                ["BusinessName"] = businessName ?? "GrowFit",
                ["ReminderType"] = reminderType,
            },
            tenantId,
            tenantId,
            userId,
            SmsClassificationsApp.Transactional,
            $"sms:membership.expiry:{membershipId:D}:{reminderType}:{expiryDate:yyyy-MM-dd}",
            null,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> ResolvePhoneAsync(Guid tenantId, MemberProfile member, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(member.Phone))
        {
            return member.Phone;
        }

        if (member.UserId is Guid userId)
        {
            var user = await _users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
            return user?.Phone;
        }

        return null;
    }

    private async Task<string?> ResolveBusinessNameAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var profile = await _businesses.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(profile?.LegalName))
        {
            return profile!.LegalName;
        }

        var tenant = await _tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        return tenant?.Name;
    }

    private static string DisplayName(MemberProfile member)
    {
        var name = $"{member.FirstName} {member.LastName}".Trim();
        return string.IsNullOrWhiteSpace(name) ? "Member" : name;
    }
}
