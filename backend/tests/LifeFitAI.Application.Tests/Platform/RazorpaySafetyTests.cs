using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Platform;

namespace LifeFitAI.Application.Tests.Platform;

public sealed class RazorpaySafetyTests
{
    [Fact]
    public void Signature_uses_the_raw_body_and_rejects_the_other_secret()
    {
        const string body = "{\"event\":\"subscription.activated\"}";
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes("hook"), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

        RazorpaySignatures.Matches("hook", body, signature).Should().BeTrue();
        RazorpaySignatures.Matches("other", body, signature).Should().BeFalse();
        RazorpaySignatures.Matches("hook", body + " ", signature).Should().BeFalse();
    }

    [Fact]
    public void Later_subscription_state_does_not_move_backward()
    {
        RazorpaySubscriptionState.CanMove("Active", "Authenticated").Should().BeFalse();
        RazorpaySubscriptionState.CanMove("Active", "Halted").Should().BeTrue();
        RazorpaySubscriptionState.CanMove("Cancelled", "Active").Should().BeFalse();
        RazorpaySubscriptionState.GrantsAccess("Active").Should().BeTrue();
        RazorpaySubscriptionState.GrantsAccess("Authenticated").Should().BeTrue();
        RazorpaySubscriptionState.GrantsAccess("Pending").Should().BeFalse();
    }

    [Fact]
    public void Recorded_payment_counts_even_before_the_subscription_turns_active()
    {
        var start = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc);

        new RazorpayRemoteSubscription("sub_1", "created", "plan_1", null, null, null, PaidCount: 1).PaymentRecorded.Should().BeTrue();
        new RazorpayRemoteSubscription("sub_1", "authenticated", "plan_1", null, null, null).PaymentRecorded.Should().BeTrue();
        new RazorpayRemoteSubscription("sub_1", "created", "plan_1", start, null, null).PaymentRecorded.Should().BeFalse();
    }

    [Fact]
    public void Blank_secret_keeps_the_saved_protected_value()
    {
        var setting = RazorpayEnvironmentSetting.Create(RazorpayEnvironmentSetting.Test, DateTime.UtcNow);
        setting.Save(true, true, "rzp_test_key", "protected-key", "protected-hook", "INR", DateTime.UtcNow);

        setting.Save(true, true, "rzp_test_key", " ", null, "INR", DateTime.UtcNow);

        setting.ProtectedKeySecret.Should().Be("protected-key");
        setting.ProtectedWebhookSecret.Should().Be("protected-hook");
        setting.KeyId.Should().Be("rzp_test_key");
    }

    [Fact]
    public void One_time_orders_are_told_apart_from_legacy_subscriptions()
    {
        RazorpayOrders.IsOrder("order_Nx123").Should().BeTrue();
        RazorpayOrders.IsOrder("sub_Nx123").Should().BeFalse();
        RazorpayOrders.IsOrder(null).Should().BeFalse();
        RazorpaySubscriptionState.CanMove("Created", "Active").Should().BeTrue();
        RazorpaySubscriptionState.CanMove("Failed", "Active").Should().BeTrue();
        RazorpaySubscriptionState.FromEvent("payment.captured").Should().BeEmpty();
    }

    [Fact]
    public void Price_converts_to_minor_units_without_inventing_a_currency()
    {
        RazorpayMoney.TryMinor(499m, "inr", out var minor, out var currency).Should().BeTrue();
        minor.Should().Be(49900);
        currency.Should().Be("INR");
        RazorpayMoney.TryMinor(0m, "INR", out _, out _).Should().BeFalse();
    }
}
