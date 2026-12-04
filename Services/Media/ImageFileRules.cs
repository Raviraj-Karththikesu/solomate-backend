namespace Solo_Mate_backend.Services.Media;

/// <summary>
/// Rules for user-uploaded photos (profile pictures, place photos). The real file
/// type is decided from the first bytes, never from the file name or the
/// client's Content-Type, and only JPEG, PNG and WebP are accepted.
/// </summary>
public static class ImageFileRules
{
    public const long MaxBytes = 5 * 1024 * 1024;

    public const int MaxPhotosPerPlace = 10;

    /// <summary>Returns the media type for a supported image header, or null.</summary>
    public static string? Detect(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF)
            return "image/jpeg";

        if (head.Length >= 8 && head[..8].SequenceEqual(
                new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "image/png";

        if (head.Length >= 12 && head[..4].SequenceEqual("RIFF"u8) && head.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";

        return null;
    }

    /// <summary>
    /// Copies the upload into memory (capped at <see cref="MaxBytes"/>) and checks its type.
    /// </summary>
    public static async Task<(byte[] Bytes, string MediaType)> ReadAsync(
        Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
                throw new MediaException(MediaError.TooLarge, "The photo must be 5 MB or smaller.");
            buffer.Write(chunk, 0, read);
        }

        var bytes = buffer.ToArray();
        if (bytes.Length == 0)
            throw new MediaException(MediaError.Invalid, "The file is empty.");

        var type = Detect(bytes)
            ?? throw new MediaException(MediaError.UnsupportedType, "Use a JPG, PNG or WebP photo.");

        return (bytes, type);
    }
}

public enum MediaError
{
    Invalid,
    TooLarge,
    UnsupportedType,
    NotFound,
    Limit,
    StorageUnavailable
}

public sealed class MediaException(MediaError error, string message) : Exception(message)
{
    public MediaError Error { get; } = error;
}
