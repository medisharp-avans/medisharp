using Microsoft.EntityFrameworkCore;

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

    /// <summary>
    /// Marks removed attachments as <see cref="EntityState.Deleted"/> and promotes newly attached
    /// entries with pre-assigned IDs from <see cref="EntityState.Modified"/> to <see cref="EntityState.Added"/>.
    /// </summary>
    public static void SyncAttachmentStates(
        DbContext context,
        ICollection<Attachment> currentAttachments,
        IEnumerable<Attachment> attachmentsToRemove)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(currentAttachments);
        ArgumentNullException.ThrowIfNull(attachmentsToRemove);

        var removedList = attachmentsToRemove.ToList();
        var idsToRemove = removedList.Select(a => a.Id).ToHashSet();

        foreach (var attachment in removedList)
        {
            currentAttachments.Remove(attachment);

            var entry = context.ChangeTracker.Entries<Attachment>()
                .FirstOrDefault(e => e.Entity.Id == attachment.Id);

            if (entry is not null)
            {
                entry.State = EntityState.Deleted;
            }
            else
            {
                context.Attach(attachment);
                context.Entry(attachment).State = EntityState.Deleted;
            }
        }

        var activeAttachmentIds = currentAttachments.Select(a => a.Id).ToHashSet();

        foreach (var entry in context.ChangeTracker.Entries<Attachment>())
        {
            if (!idsToRemove.Contains(entry.Entity.Id) &&
                activeAttachmentIds.Contains(entry.Entity.Id) &&
                entry.State == EntityState.Modified)
            {
                entry.State = EntityState.Added;
            }
        }
    }
}