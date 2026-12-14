using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Server.Tests.Utils
{
    /// <summary>
    /// Reads the emails that the API writes to its pickup folder instead of sending them
    /// (SMTP__PickupDirectory in the 'Tests' launch profile), for example to get the login code.
    /// </summary>
    public static class TestMailbox
    {
        /// <summary>Must match SMTP__PickupDirectory of the 'Tests' launch profile (relative to Server).</summary>
        public static string Directory { get; } = Path.Combine(AppServer.RepositoryRoot, "Server", "bin", "test-mails");

        private static readonly Regex _code = new(@"verificatiecode is: (\d{6})", RegexOptions.Compiled);

        /// <summary>The emails that are in the folder now. Pass it to <see cref="WaitForLoginCode"/> to skip older emails.</summary>
        public static HashSet<string> Snapshot() =>
            System.IO.Directory.Exists(Directory) ? [.. System.IO.Directory.GetFiles(Directory, "*.eml")] : [];

        /// <summary>
        /// True when an email to this address arrived after the snapshot. The API writes the email before it
        /// answers the login request, so check this after the answer is shown; no waiting is needed.
        /// </summary>
        public static bool HasMailTo(string email, HashSet<string> before) =>
            Snapshot().Except(before).Any(file =>
            {
                try
                {
                    return File.ReadAllText(file).Contains($"To: {email}", StringComparison.OrdinalIgnoreCase);
                }
                catch (IOException)
                {
                    return true; // Still being written, so it did arrive
                }
            });

        /// <summary>Waits for a new email to the specified address and returns its readable contents.</summary>
        public static string WaitForMailTo(string email, HashSet<string> before)
        {
            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed < TestSettings.Timeout)
            {
                foreach (var file in Snapshot().Except(before))
                {
                    string text;
                    try
                    {
                        text = File.ReadAllText(file);
                    }
                    catch (IOException)
                    {
                        continue;
                    }

                    if (text.Contains($"To: {email}", StringComparison.OrdinalIgnoreCase))
                    {
                        return MakeReadable(text);
                    }
                }

                Thread.Sleep(100);
            }

            throw new TimeoutException(
                $"No email to {email} in {Directory} within {TestSettings.Timeout.TotalSeconds} s.");
        }

        public static string WaitForLoginCode(string email, HashSet<string> before) =>
            WaitForMatch(email, before, _code, "login code");

        public static string WaitForPasswordResetLink(string email, HashSet<string> before) =>
            WaitForMatch(email, before, _resetLink, "password reset link");

        private static readonly Regex _resetLink = new(@"https?://[^/\s]+/(wachtwoord-herstellen\?token=[A-Za-z0-9_-]+)", RegexOptions.Compiled);

        private static string WaitForMatch(string email, HashSet<string> before, Regex pattern, string description)
        {
            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed < TestSettings.Timeout)
            {
                foreach (var file in Snapshot().Except(before))
                {
                    string text;
                    try
                    {
                        text = MakeReadable(File.ReadAllText(file));
                    }
                    catch (IOException)
                    {
                        continue; // Still being written; try again on the next round
                    }

                    if (!text.Contains($"To: {email}", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var match = pattern.Match(text);
                    if (!match.Success)
                        continue;

                    File.Delete(file);
                    TestLog.Step($"{description} for {email} read from the test mailbox");
                    return match.Groups[1].Value;
                }
                Thread.Sleep(100);
            }

            throw new TimeoutException(
                $"No {description} for {email} in {Directory} within {TestSettings.Timeout.TotalSeconds} s. " +
                "Is the API started with the 'Tests' launch profile?");
        }

        private static string MakeReadable(string text) =>
            text.Replace("=\r\n", "").Replace("=\n", "").Replace("=3D", "=");
    }
}
