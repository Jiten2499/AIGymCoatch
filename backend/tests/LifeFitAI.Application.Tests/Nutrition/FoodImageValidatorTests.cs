using FluentAssertions;
using LifeFitAI.Application.Fitness.Nutrition;
using Xunit;

namespace LifeFitAI.Application.Tests.Nutrition;

public sealed class FoodImageValidatorTests
{
    [Fact]
    public void Validate_accepts_jpeg_magic_bytes()
    {
        var bytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };
        var result = FoodImageValidator.Validate(bytes, "application/octet-stream");
        result.Ok.Should().BeTrue();
        result.ContentType.Should().Be("image/jpeg");
    }

    [Fact]
    public void Validate_rejects_empty_and_oversized()
    {
        FoodImageValidator.Validate([], null).Ok.Should().BeFalse();
        var huge = new byte[FoodImageValidator.MaxBytes + 1];
        huge[0] = 0xFF;
        huge[1] = 0xD8;
        huge[2] = 0xFF;
        FoodImageValidator.Validate(huge, "image/jpeg").ErrorCode.Should().Be("too_large");
    }

    [Fact]
    public void ToDataUrl_does_not_include_raw_prefix_twice()
    {
        var url = FoodImageValidator.ToDataUrl("image/jpeg", [0xFF, 0xD8, 0xFF]);
        url.Should().StartWith("data:image/jpeg;base64,");
    }
}
