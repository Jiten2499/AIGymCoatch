using FluentAssertions;
using LifeFitAI.Domain.Sms;
using Xunit;

namespace LifeFitAI.Application.Tests.Sms;

public sealed class SmsProviderConfigurationTests
{
    [Fact]
    public void Update_rejects_non_msg91_base_url()
    {
        var configuration = SmsProviderConfiguration.CreateDefaults(Guid.NewGuid());
        configuration.Update(
            "GROWFT",
            "123",
            "https://evil.example",
            "91",
            "91",
            15,
            5,
            30,
            false,
            "otp",
            "",
            "",
            "",
            "",
            "",
            "",
            true,
            false,
            false,
            false,
            false,
            false,
            false);

        configuration.BaseUrl.Should().Be("https://control.msg91.com");
    }

    [Fact]
    public void ResolveTemplateId_requires_enabled_flow()
    {
        var configuration = SmsProviderConfiguration.CreateDefaults(Guid.NewGuid());
        configuration.Update(
            "GROWFT",
            "123",
            "https://control.msg91.com",
            "91",
            "91",
            15,
            5,
            30,
            true,
            "flow-otp",
            "",
            "",
            "",
            "",
            "",
            "",
            false,
            false,
            false,
            false,
            false,
            false,
            false);

        configuration.ResolveTemplateId("OTP").Should().BeNull();

        configuration.Update(
            "GROWFT",
            "123",
            "https://control.msg91.com",
            "91",
            "91",
            15,
            5,
            30,
            true,
            "flow-otp",
            "",
            "",
            "",
            "",
            "",
            "",
            true,
            false,
            false,
            false,
            false,
            false,
            false);

        configuration.ResolveTemplateId("OTP").Should().Be("flow-otp");
    }

    [Fact]
    public void ReplaceAuthKey_marks_secret_configured()
    {
        var configuration = SmsProviderConfiguration.CreateDefaults(Guid.NewGuid());
        configuration.HasAuthKey.Should().BeFalse();
        configuration.ReplaceAuthKey("protected-value");
        configuration.HasAuthKey.Should().BeTrue();
        configuration.ProtectedAuthKey.Should().Be("protected-value");
    }
}
