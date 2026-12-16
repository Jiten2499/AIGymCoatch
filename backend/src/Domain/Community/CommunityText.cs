using System.Text;

namespace LifeFitAI.Domain.Community;

public static class CommunityText
{
    public const int CaptionLimit = 500;

    public const int CommentLimit = 300;

    public const int ReportLimit = 500;

    public static bool TryClean(string? value, int limit, bool required, out string text)
    {
        text = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return !required;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Trim())
        {
            if (character is '<' or '>' || (char.IsControl(character) && character is not '\n' and not '\r'))
            {
                continue;
            }

            builder.Append(character);
        }

        text = builder.ToString().Trim();
        if (text.Length > limit)
        {
            text = string.Empty;
            return false;
        }

        return !required || text.Length > 0;
    }

    public static string? RequestId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > 64)
        {
            return null;
        }

        foreach (var character in trimmed)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_')
            {
                return null;
            }
        }

        return trimmed;
    }

    public static bool IsImage(string? contentType) =>
        contentType != null
        && (contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
            || contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase)
            || contentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase));

    public static string RecordDescription(string exerciseName, decimal? weight, int? reps) =>
        weight is > 0 && reps is > 0 ? $"{exerciseName} — {weight:0.##} kg × {reps} reps." : exerciseName;
}
