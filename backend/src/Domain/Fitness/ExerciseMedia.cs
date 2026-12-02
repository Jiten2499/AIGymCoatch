using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Fitness;

public enum ExerciseMediaType
{
    Video = 0,
    Thumbnail = 1,
}

public enum ExerciseMediaStatus
{
    Pending = 0,
    Approved = 1,
    Published = 2,
    Archived = 3,
}

public enum ExerciseMediaStorageProvider
{
    GoogleDrive = 0,
}

public sealed class ExerciseMedia : BaseEntity
{
    private ExerciseMedia()
    {
    }

    public Guid ExerciseId { get; private set; }

    public ExerciseMediaType MediaType { get; private set; }

    public ExerciseMediaStorageProvider StorageProvider { get; private set; }

    public string ProviderFileId { get; private set; } = string.Empty;

    public string? ParentFolderId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long FileSizeBytes { get; private set; }

    public int? DurationSeconds { get; private set; }

    public bool IsPrimary { get; private set; }

    public int DisplayOrder { get; private set; }

    public ExerciseMediaStatus Status { get; private set; }

    public static ExerciseMedia Create(
        Guid id,
        Guid exerciseId,
        ExerciseMediaType mediaType,
        string providerFileId,
        string? parentFolderId,
        string fileName,
        string contentType,
        long fileSizeBytes,
        int? durationSeconds,
        bool isPrimary,
        int displayOrder) =>
        new()
        {
            Id = id,
            ExerciseId = exerciseId,
            MediaType = mediaType,
            StorageProvider = ExerciseMediaStorageProvider.GoogleDrive,
            ProviderFileId = providerFileId.Trim(),
            ParentFolderId = parentFolderId,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            FileSizeBytes = fileSizeBytes,
            DurationSeconds = durationSeconds,
            IsPrimary = isPrimary,
            DisplayOrder = displayOrder,
            Status = ExerciseMediaStatus.Pending,
        };

    public void Publish()
    {
        Status = ExerciseMediaStatus.Published;
        IsPrimary = true;
    }

    public void ClearPrimary() => IsPrimary = false;

    public void Archive()
    {
        Status = ExerciseMediaStatus.Archived;
        IsPrimary = false;
    }

    public void UpdateMetadata(int? durationSeconds, int displayOrder)
    {
        DurationSeconds = durationSeconds;
        DisplayOrder = displayOrder;
    }
}
