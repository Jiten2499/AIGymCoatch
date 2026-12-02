using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.ExerciseMedia;

public sealed record ExerciseMediaResponse(
    Guid Id,
    Guid ExerciseId,
    string MediaType,
    string StorageProvider,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    int? DurationSeconds,
    bool IsPrimary,
    int DisplayOrder,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record ExerciseMediaSummary(
    Guid Id,
    bool VideoAvailable,
    string? StreamUrl,
    string? ThumbnailUrl,
    int? DurationSeconds,
    string? ContentType);

public static class ExerciseMediaLimits
{
    public const long MaxVideoBytes = 100L * 1024 * 1024;
    public const long MaxThumbnailBytes = 5L * 1024 * 1024;

    private static readonly HashSet<string> VideoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "video/mp4",
    };

    private static readonly HashSet<string> ImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp",
    };

    public static bool IsAllowed(ExerciseMediaType mediaType, string contentType, string fileName, long size)
    {
        var extension = Path.GetExtension(fileName);
        if (mediaType == ExerciseMediaType.Video)
        {
            return VideoTypes.Contains(contentType)
                && extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase)
                && size > 0
                && size <= MaxVideoBytes;
        }

        return ImageTypes.Contains(contentType)
            && (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".webp", StringComparison.OrdinalIgnoreCase))
            && size > 0
            && size <= MaxThumbnailBytes;
    }

    public static ExerciseMediaResponse ToResponse(Domain.Fitness.ExerciseMedia media) =>
        new(
            media.Id,
            media.ExerciseId,
            media.MediaType.ToString(),
            media.StorageProvider.ToString(),
            media.FileName,
            media.ContentType,
            media.FileSizeBytes,
            media.DurationSeconds,
            media.IsPrimary,
            media.DisplayOrder,
            media.Status.ToString(),
            media.CreatedAt,
            media.UpdatedAt);

    public static ExerciseMediaSummary? ToSummary(IReadOnlyList<Domain.Fitness.ExerciseMedia> rows)
    {
        var video = rows.FirstOrDefault(item => item.MediaType == ExerciseMediaType.Video && item.Status == ExerciseMediaStatus.Published && item.IsPrimary)
            ?? rows.FirstOrDefault(item => item.MediaType == ExerciseMediaType.Video && item.Status == ExerciseMediaStatus.Published);
        if (video is null)
        {
            return null;
        }

        var thumb = rows.FirstOrDefault(item => item.MediaType == ExerciseMediaType.Thumbnail && item.Status == ExerciseMediaStatus.Published && item.IsPrimary)
            ?? rows.FirstOrDefault(item => item.MediaType == ExerciseMediaType.Thumbnail && item.Status == ExerciseMediaStatus.Published);

        return new ExerciseMediaSummary(
            video.Id,
            true,
            $"/api/v1/exercise-media/{video.Id:D}/stream",
            thumb is null ? null : $"/api/v1/exercise-media/{thumb.Id:D}/content",
            video.DurationSeconds,
            video.ContentType);
    }
}
