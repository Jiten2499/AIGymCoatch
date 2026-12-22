using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Platform;

public static class GrowFitPlatforms
{
    public const string Android = "Android";
    public const string Ios = "Ios";

    public static bool TryNormalize(string? value, out string platform)
    {
        var requested = (value ?? string.Empty).Trim();
        if (requested.Equals(Android, StringComparison.OrdinalIgnoreCase) || requested.Equals("apk", StringComparison.OrdinalIgnoreCase))
        {
            platform = Android;
            return true;
        }

        if (requested.Equals(Ios, StringComparison.OrdinalIgnoreCase) || requested.Equals("iOS", StringComparison.OrdinalIgnoreCase) || requested.Equals("ipa", StringComparison.OrdinalIgnoreCase))
        {
            platform = Ios;
            return true;
        }

        platform = string.Empty;
        return false;
    }
}

public sealed class GrowFitBuild : BaseEntity
{
    private GrowFitBuild()
    {
    }

    public string Platform { get; private set; } = GrowFitPlatforms.Android;

    public string VersionName { get; private set; } = string.Empty;

    public int VersionCode { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = "application/octet-stream";

    public long FileSize { get; private set; }

    public string StorageKey { get; private set; } = string.Empty;

    public string? DriveFileId { get; private set; }

    public string? ReleaseNotes { get; private set; }

    public bool IsPublished { get; private set; }

    public static GrowFitBuild Create(
        Guid id,
        string platform,
        string versionName,
        int versionCode,
        string fileName,
        string contentType,
        long fileSize,
        string storageKey,
        string? releaseNotes) =>
        new()
        {
            Id = id,
            Platform = platform,
            VersionName = versionName,
            VersionCode = versionCode,
            FileName = fileName,
            ContentType = contentType,
            FileSize = fileSize,
            StorageKey = storageKey,
            ReleaseNotes = releaseNotes,
            IsPublished = true,
        };

    public void MapDrive(string driveFileId)
    {
        DriveFileId = driveFileId;
        StorageKey = $"drive/{driveFileId}";
    }

    public void Publish() => IsPublished = true;

    public void Unpublish() => IsPublished = false;
}

public sealed class GrowFitReleaseSetting
{
    public const int SingletonId = 1;

    private GrowFitReleaseSetting()
    {
    }

    public int Id { get; private set; }

    public string? IosInstallUrl { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static GrowFitReleaseSetting Create(string? iosInstallUrl, DateTime utcNow) =>
        new() { Id = SingletonId, IosInstallUrl = iosInstallUrl, UpdatedAt = utcNow };

    public void SetIosInstallUrl(string? iosInstallUrl, DateTime utcNow)
    {
        IosInstallUrl = iosInstallUrl;
        UpdatedAt = utcNow;
    }
}
