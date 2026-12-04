namespace LifeFitAI.Application.Fitness.Nutrition;

public static class FoodImageValidator
{
    public const int MaxBytes = 4 * 1024 * 1024;

    public static (bool Ok, string ContentType, string Extension, string ErrorCode) Validate(ReadOnlySpan<byte> bytes, string? clientContentType)
    {
        if (bytes.Length == 0)
        {
            return (false, string.Empty, string.Empty, "empty");
        }

        if (bytes.Length > MaxBytes)
        {
            return (false, string.Empty, string.Empty, "too_large");
        }

        if (IsJpeg(bytes))
        {
            return (true, "image/jpeg", ".jpg", string.Empty);
        }

        if (IsPng(bytes))
        {
            return (true, "image/png", ".png", string.Empty);
        }

        if (IsWebp(bytes))
        {
            return (true, "image/webp", ".webp", string.Empty);
        }

        _ = clientContentType;
        return (false, string.Empty, string.Empty, "unsupported");
    }

    public static string ToDataUrl(string contentType, ReadOnlySpan<byte> bytes) =>
        $"data:{contentType};base64,{Convert.ToBase64String(bytes)}";

    private static bool IsJpeg(ReadOnlySpan<byte> bytes) =>
        bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;

    private static bool IsPng(ReadOnlySpan<byte> bytes) =>
        bytes.Length > 8
        && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
        && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;

    private static bool IsWebp(ReadOnlySpan<byte> bytes) =>
        bytes.Length > 12
        && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
        && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P';
}
