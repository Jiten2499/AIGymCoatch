using FluentAssertions;
using LifeFitAI.Application.Platform;

namespace LifeFitAI.Application.Tests.Platform;

public sealed class LogLevelTests
{
    [Theory]
    [InlineData("All", "Verbose")]
    [InlineData("debug", "Debug")]
    [InlineData("Warning", "Warning")]
    [InlineData("error", "Error")]
    public void Known_levels_are_normalized(string input, string expected)
    {
        LogLevels.TryNormalize(input, out var level).Should().BeTrue();
        level.Should().Be(expected);
    }

    [Fact]
    public void Unknown_level_is_rejected()
    {
        LogLevels.TryNormalize("trace-everything", out var level).Should().BeFalse();
        level.Should().BeEmpty();
    }
}
