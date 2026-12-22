namespace LifeFitAI.Domain.Platform;

public sealed class GrowFitUploadSession
{
    public const string Open = "Open";
    public const string Completed = "Completed";
    public const string Failed = "Failed";

    private GrowFitUploadSession()
    {
    }

    public Guid Id { get; private set; }

    public string Platform { get; private set; } = GrowFitPlatforms.Android;

    public string VersionName { get; private set; } = string.Empty;

    public int VersionCode { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = "application/octet-stream";

    public long FileSize { get; private set; }

    public string? ReleaseNotes { get; private set; }

    public int ChunkSize { get; private set; }

    public int ChunkCount { get; private set; }

    public string ReceivedIndexes { get; private set; } = string.Empty;

    public string Status { get; private set; } = Open;

    public DateTime ExpiresAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public static GrowFitUploadSession Start(
        Guid id,
        string platform,
        string versionName,
        int versionCode,
        string fileName,
        string contentType,
        long fileSize,
        string? releaseNotes,
        int chunkSize,
        int chunkCount,
        Guid? createdBy,
        DateTime utcNow) =>
        new()
        {
            Id = id,
            Platform = platform,
            VersionName = versionName,
            VersionCode = versionCode,
            FileName = fileName,
            ContentType = contentType,
            FileSize = fileSize,
            ReleaseNotes = releaseNotes,
            ChunkSize = chunkSize,
            ChunkCount = chunkCount,
            Status = Open,
            CreatedBy = createdBy,
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
            ExpiresAt = utcNow.AddHours(6),
        };

    public bool AcceptChunk(int index, DateTime utcNow)
    {
        if (Status != Open || index < 0 || index >= ChunkCount || utcNow > ExpiresAt)
        {
            return false;
        }

        var received = ParseIndexes();
        if (received.Add(index))
        {
            ReceivedIndexes = string.Join(',', received.Order());
        }

        UpdatedAt = utcNow;
        return true;
    }

    public bool HasEveryChunk() => ParseIndexes().Count == ChunkCount;

    public void Complete(DateTime utcNow)
    {
        Status = Completed;
        UpdatedAt = utcNow;
    }

    public void Fail(DateTime utcNow)
    {
        Status = Failed;
        UpdatedAt = utcNow;
    }

    private HashSet<int> ParseIndexes() =>
        string.IsNullOrWhiteSpace(ReceivedIndexes)
            ? []
            : ReceivedIndexes.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
}
