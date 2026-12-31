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
    /// within the configured storage root, and removes the attachment folder when it is empty afterwards.
    /// File I/O errors are logged (attachment ID and exception type only) and otherwise ignored,
    /// so committed database changes are not blocked.
    /// </summary>
    /// <param name="configuration">The application configuration used to resolve the attachment storage root.</param>
    /// <param name="removedAttachments">The collection of removed attachments whose files should be deleted from disk.</param>
    /// <param name="logger">Optional logger that records files that could not be deleted.</param>
    public static void DeleteRemovedFilesFromDisk(
        IConfiguration? configuration,
        IEnumerable<Attachment> removedAttachments,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(removedAttachments);

        var root = GetStorageRoot(configuration);

        foreach (var attachment in removedAttachments)
        {
            var fullPath = TryResolveSafePath(configuration, attachment.StorageKey);
            if (fullPath is null || !File.Exists(fullPath))
                continue;

            try
            {
                File.Delete(fullPath);

                var directory = Path.GetDirectoryName(fullPath);
                if (directory is not null
                    && !string.Equals(directory, root, StringComparison.Ordinal)
                    && Directory.Exists(directory)
                    && !Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger?.LogWarning(
                    "Could not delete the file of attachment {AttachmentId} from disk ({ExceptionType}).",
                    attachment.Id,
                    ex.GetType().Name);
            }
        }
    }
}