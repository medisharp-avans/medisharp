namespace Server.Utils
{
    /// <summary>Location of the uploaded attachments. Their metadata is in the database, the files are not.</summary>
    public static class AttachmentStorage
    {
        /// <summary>The folder from <c>Attachments:StoragePath</c>, or a folder in the user profile when it is not set.</summary>
        public static string GetRoot(IConfiguration configuration) =>
            Path.GetFullPath(configuration["Attachments:StoragePath"] ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MediSharp", "attachments"));
    }
}
