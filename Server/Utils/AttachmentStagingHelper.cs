namespace Server.Utils;

/// <summary>
/// Provides reusable helpers for validating uploaded files, detecting supported media types
/// from file signatures, and staging attachments on disk under generated storage keys.
/// </summary>
public static class AttachmentStagingHelper
{
    /// <summary>
    /// Validates an uploaded file's name, length, stream integrity, and binary signature,
    /// then writes its contents under a generated key inside <paramref name="directory"/>.
    /// </summary>
    /// <param name="file">The uploaded form file to validate and stage.</param>
    /// <param name="directory">The target folder on disk where the file will be written.</param>
    /// <param name="directoryKey">The relative folder segment included in the returned <see cref="Attachment.StorageKey"/>.</param>
    /// <param name="cancellationToken">A token to observe while reading and writing the file.</param>
    /// <returns>
    /// A populated <see cref="Attachment"/> metadata record when validation and writing succeed,
    /// or <see langword="null"/> if the file fails validation or has an unsupported format.
    /// </returns>
    public static async Task<Attachment?> StageAttachmentAsync(
        IFormFile file,
        string directory,
        string directoryKey,
        CancellationToken cancellationToken)
    {
        // Reject missing, overly long, or path-containing file names and control characters.
        var name = file.FileName;
        if (string.IsNullOrWhiteSpace(name) ||
            name.Length > 255 ||
            name != Path.GetFileName(name) ||
            name.IndexOfAny(['/', '\\', ':']) >= 0 ||
            name.Any(char.IsControl))
            return null;

        // Ensure positive length within a single byte array allocation limit.
        if (file.Length <= 0 || file.Length > int.MaxValue)
            return null;

        // Read the exact expected byte count and verify no trailing bytes remain in the stream.
        var data = new byte[file.Length];
        await using var source = file.OpenReadStream();
        try
        {
            await source.ReadExactlyAsync(data, cancellationToken);
        }
        catch (EndOfStreamException)
        {
            return null;
        }

        if (source.ReadByte() != -1)
            return null;

        // Verify that the file signature matches the lowercased file extension.
        var contentType = DetectType(data, Path.GetExtension(name).ToLowerInvariant());
        if (contentType is null)
            return null;

        // Store under a random key rather than the caller-supplied file name.
        Directory.CreateDirectory(directory);
        var key = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(Path.Combine(directory, key), data, cancellationToken);

        return new Attachment
        {
            FileName = name,
            ContentType = contentType,
            StorageKey = Path.Combine(directoryKey, key),
            SizeInBytes = data.Length
        };
    }

    /// <summary>
    /// Identifies the MIME content type of <paramref name="data"/> by checking both the
    /// normalized file <paramref name="extension"/> and matching binary header/footer markers.
    /// </summary>
    /// <param name="data">The raw file bytes to inspect.</param>
    /// <param name="extension">The normalized file extension (for example, <c>".pdf"</c> or <c>".png"</c>).</param>
    /// <returns>
    /// <c>"application/pdf"</c>, <c>"image/jpeg"</c>, or <c>"image/png"</c> when recognized;
    /// otherwise <see langword="null"/>.
    /// </returns>
    public static string? DetectType(byte[] data, string extension)
    {
        // PDF: starts with %PDF- and contains %%EOF within the last 1024 bytes.
        if (extension == ".pdf" && data.AsSpan().StartsWith("%PDF-"u8) &&
            data.AsSpan(Math.Max(0, data.Length - 1024)).IndexOf("%%EOF"u8) >= 0)
            return "application/pdf";

        // JPEG: starts with SOI (FF D8) and ends with EOI (FF D9).
        if (extension is ".jpg" or ".jpeg" && data.Length >= 4 &&
            data[0] == 255 && data[1] == 216 && data[^2] == 255 && data[^1] == 217)
            return "image/jpeg";

        // PNG: starts with the 8-byte PNG signature and ends with the IEND chunk marker.
        if (extension == ".png" &&
            data.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            data.Length >= 24 && data.AsSpan(data.Length - 8, 4).SequenceEqual("IEND"u8))
            return "image/png";

        return null;
    }
}