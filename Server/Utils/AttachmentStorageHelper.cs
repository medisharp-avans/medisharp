namespace Server.Utils;

/// <summary>
/// Provides shared path resolution, traversal-protection, and disk cleanup helpers for
/// storing, retrieving, and deleting attachment files outside the web root.
/// </summary>
public static class AttachmentStorageHelper
{
    /// <summary>
    /// Resolves the normalized root directory used for attachment storage from configuration,
    /// falling back to the local application data folder when no path is configured.
    /// </summary>
    /// <param name="configuration">The application configuration (may be <see langword="null"/>) containing optional <c>Attachments:StoragePath</c>.</param>
    /// <returns>The full normalized path to the attachment storage root directory.</returns>
    public static string GetStorageRoot(IConfiguration? configuration) =>
        Path.GetFullPath(configuration?["Attachments:StoragePath"] ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MediSharp",
            "attachments"));

    /// <summary>
    /// Combines <paramref name="storageKey"/> with the configured attachment storage root and verifies
    /// that the resulting path stays within that root directory.
    /// </summary>
    /// <param name="configuration">The application configuration used to resolve the storage root.</param>
    /// <param name="storageKey">The relative storage key identifying the attachment on disk.</param>
    /// <returns>
    /// The full normalized file path when <paramref name="storageKey"/> is valid and stays inside the storage root;
    /// otherwise <see langword="null"/>.
    /// </returns>
    public static string? TryResolveSafePath(IConfiguration? configuration, string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            return null;

        var root = GetStorageRoot(configuration);
        var fullPath = Path.GetFullPath(Path.Combine(root, storageKey));
        var relative = Path.GetRelativePath(root, fullPath);

        // Reject relative traversal outside root or rooted paths on another drive/volume.
        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            return null;

        return fullPath;
    }

    /// <summary>
    /// Safely deletes the underlying files on disk for the specified removed <paramref name="removedAttachments"/>
    /// within the configured storage root. File I/O errors are ignored so committed database changes are not blocked.
    /// </summary>
    /// <param name="configuration">The application configuration used to resolve the attachment storage root.</param>
    /// <param name="removedAttachments">The collection of removed attachments whose files should be deleted from disk.</param>
    public static void DeleteRemovedFilesFromDisk(IConfiguration? configuration, IEnumerable<Attachment> removedAttachments)
    {
        ArgumentNullException.ThrowIfNull(removedAttachments);

        foreach (var attachment in removedAttachments)
        {
            var fullPath = TryResolveSafePath(configuration, attachment.StorageKey);
            if (fullPath is not null && File.Exists(fullPath))
            {
                try
                {
                    File.Delete(fullPath);
                }
                catch (IOException)
                {
                }
            }
        }
    }
}