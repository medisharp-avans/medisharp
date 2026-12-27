namespace Server.Utils;

/// <summary>
/// Provides shared path resolution and traversal-protection helpers for
/// storing and retrieving attachment files outside the web root.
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
}