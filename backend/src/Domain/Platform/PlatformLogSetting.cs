namespace LifeFitAI.Domain.Platform;

public sealed class PlatformLogSetting
{
    public const int SingletonId = 1;

    private PlatformLogSetting()
    {
    }

    public int Id { get; private set; }

    public string Level { get; private set; } = "Information";

    public DateTime UpdatedAt { get; private set; }

    public static PlatformLogSetting Create(string level, DateTime utcNow) =>
        new() { Id = SingletonId, Level = level, UpdatedAt = utcNow };

    public void SetLevel(string level, DateTime utcNow)
    {
        Level = level;
        UpdatedAt = utcNow;
    }
}
