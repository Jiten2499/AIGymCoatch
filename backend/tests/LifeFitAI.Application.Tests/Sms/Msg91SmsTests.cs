using FluentAssertions;
using LifeFitAI.Application.Sms;
using LifeFitAI.Infrastructure.Sms;
using Xunit;

namespace LifeFitAI.Application.Tests.Sms;

public sealed class PhoneNumberNormalizerTests
{
    private readonly PhoneNumberNormalizer _sut = new();

    [Theory]
    [InlineData("9876543210", "91", "+919876543210")]
    [InlineData("+91 98765 43210", "91", "+919876543210")]
    [InlineData("919876543210", "91", "+919876543210")]
    public void TryNormalize_accepts_indian_numbers(string raw, string country, string expected)
    {
        _sut.TryNormalize(raw, country, out var e164).Should().BeTrue();
        e164.Should().Be(expected);
    }

    [Fact]
    public void Mask_hides_middle_digits()
    {
        _sut.Mask("+919876543210").Should().Match(value => value.StartsWith("+91") && value.EndsWith("3210") && value.Contains('*'));
    }

    [Fact]
    public void Hash_is_stable()
    {
        _sut.Hash("+919876543210").Should().Be(_sut.Hash("+919876543210"));
        _sut.Hash("+919876543210").Should().NotBe(_sut.Hash("+919876543211"));
    }
}

public sealed class Msg91RequestBuilderTests
{
    [Fact]
    public void BuildFlowBody_maps_template_and_variables()
    {
        var body = Msg91RequestBuilder.BuildFlowBody(
            "tpl-1",
            "+919876543210",
            new Dictionary<string, string> { ["VAR1"] = "Ada", ["OTP"] = "123456" });

        body.Should().Contain("\"template_id\":\"tpl-1\"");
        body.Should().Contain("\"mobiles\":\"919876543210\"");
        body.Should().Contain("\"VAR1\":\"Ada\"");
        body.Should().Contain("\"OTP\":\"123456\"");
        body.Should().NotContain("+91");
    }

    [Fact]
    public void ResolveTemplateId_maps_codes()
    {
        var templates = new Msg91TemplateOptions { Otp = "otp-id", MembershipActivated = "act-id" };
        Msg91RequestBuilder.ResolveTemplateId(templates, SmsTemplateCodes.Otp).Should().Be("otp-id");
        Msg91RequestBuilder.ResolveTemplateId(templates, SmsTemplateCodes.MembershipActivated).Should().Be("act-id");
        Msg91RequestBuilder.ResolveTemplateId(templates, "UNKNOWN").Should().BeEmpty();
    }
}

public sealed class Msg91ResponseParserTests
{
    [Fact]
    public void Parse_success_extracts_message_id()
    {
        var result = Msg91ResponseParser.Parse(200, """{"type":"success","message":"OK","message_id":"abc-123"}""");
        result.Succeeded.Should().BeTrue();
        result.ProviderMessageId.Should().Be("abc-123");
    }

    [Fact]
    public void Parse_auth_failure_is_permanent()
    {
        var result = Msg91ResponseParser.Parse(401, """{"type":"error","message":"invalid auth"}""");
        result.Succeeded.Should().BeFalse();
        result.Transient.Should().BeFalse();
        result.FailureCode.Should().Be(SmsErrors.AuthenticationFailed.Code);
    }

    [Fact]
    public void Parse_rate_limit_is_transient()
    {
        var result = Msg91ResponseParser.Parse(429, "{}");
        result.Transient.Should().BeTrue();
        result.FailureCode.Should().Be(SmsErrors.RateLimited.Code);
    }

    [Fact]
    public void Parse_template_error_is_mapped()
    {
        var result = Msg91ResponseParser.Parse(200, """{"type":"error","message":"Invalid template id"}""");
        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().Be(SmsErrors.TemplateRejected.Code);
    }
}

public sealed class SmsDisabledBehaviorTests
{
    [Fact]
    public void SmsSendResult_Disabled_uses_stable_code()
    {
        var result = SmsSendResult.Disabled();
        result.Succeeded.Should().BeFalse();
        result.FailureCode.Should().Be(SmsErrors.Disabled.Code);
    }
}
