using System.Collections.Concurrent;
using System.Diagnostics;

namespace Server.Tests.Utils
{
    /// <summary>
    /// Starts the API and the Vue client for the end-to-end tests and stops them after the test run,
    /// so the tests also work with a plain 'dotnet test'. An app that is already running
    /// (for example started from Visual Studio) is used as it is and is not stopped afterwards.
    /// </summary>
    public static class AppServer
    {
        private static readonly TimeSpan _startTimeout = TimeSpan.FromSeconds(90);
        private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(500);
        private static readonly List<Process> _started = [];

        // Only used to check whether an app answers. The development certificate is accepted without checking it.
        private static readonly HttpClient _httpClient = new(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
        })
        { Timeout = TimeSpan.FromSeconds(2) };

        private static bool _isStarted;

#if DEBUG
        private const string Configuration = "Debug";
#else
        private const string Configuration = "Release";
#endif

        /// <summary>Starts the API and the client once for the whole test run; later calls do nothing.</summary>
        public static async Task EnsureStartedAsync()
        {
            if (_isStarted) return;

            var root = RepositoryRoot;

            // Same as the 'Tests' launch profile in Visual Studio: the URL of ApiUrl and the test database.
            // '--no-build' because the API is already built together with this test project.
            await StartAsync("API", TestSettings.ApiUrl, Path.Combine(root, "Server"),
                "dotnet", ["run", "--no-build", "-c", Configuration, "--launch-profile", "Tests"]);

            // The client is built once and served with 'vite preview', like in production. The dev server compiles
            // a page when a test first opens it, which is slow and can make that first test time out.
            // Vite is started with node directly, because npm.cmd cannot be started reliably without a shell on Windows.
            // Run 'npm install' in Client once before the first test run.
            var client = Path.Combine(root, "Client");
            var vite = Path.Combine("node_modules", "vite", "bin", "vite.js");
            // Its own folder, so the build of the tests does not overwrite Client/dist
            string[] viteArguments = ["--mode", "test", "--outDir", Path.Combine("node_modules", ".e2e-dist")];

            // An already running client (for example 'npm run dev') is used as it is, so then nothing is built
            if (!await IsRunningAsync(TestSettings.ClientUrl))
                await BuildAsync(client, [vite, "build", .. viteArguments]);

            var port = new Uri(TestSettings.ClientUrl).Port.ToString();
            // API_URL is read by the proxy in vite.config.ts, so /api goes to the API started above.
            await StartAsync("Client", TestSettings.ClientUrl, client,
                "node", [vite, "preview", .. viteArguments, "--port", port, "--strictPort"],
                new() { ["API_URL"] = TestSettings.ApiUrl });

            _isStarted = true;
        }

        /// <summary>Builds the client and fails with the output of the build when it does not succeed.</summary>
        private static async Task BuildAsync(string workingDirectory, string[] arguments)
        {
            TestLog.Logger.Information("Building the client...");
            using var process = Process.Start(new ProcessStartInfo("node", arguments)
            {
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            if (process.ExitCode != 0)
            {
                Stop();
                throw new InvalidOperationException(
                    $"Building the client failed:{Environment.NewLine}{await output}{await errors}");
            }
        }

        /// <summary>Stops only the apps that this class started.</summary>
        public static void Stop()
        {
            foreach (var process in _started)
            {
                // 'dotnet run' starts the app as a child process, so the whole process tree is stopped
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                process.Dispose();
            }
            _started.Clear();
            _isStarted = false;
        }

        /// <summary>
        /// Starts one app and waits until it answers on its URL.
        /// Fails with the last output of the app when it stops or does not answer within the start timeout.
        /// </summary>
        private static async Task StartAsync(string name, string url, string workingDirectory, string fileName, string[] arguments,
            Dictionary<string, string>? environment = null)
        {
            if (await IsRunningAsync(url))
            {
                TestLog.Logger.Information("{App} is already running on {Url}, using that one", name, url);
                if (environment != null)
                    TestLog.Logger.Warning("{App} was not started by the tests, so it may not use {Environment}. " +
                        "Stop it (for example 'npm run dev') if the tests cannot reach the test API.",
                        name, string.Join(", ", environment.Select(e => $"{e.Key}={e.Value}")));
                return;
            }

            TestLog.Logger.Information("Starting {App} on {Url}...", name, url);
            var lastOutput = new ConcurrentQueue<string>();
            var process = new Process
            {
                StartInfo = new ProcessStartInfo(fileName, arguments)
                {
                    WorkingDirectory = workingDirectory,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                },
            };
            foreach (var (key, value) in environment ?? [])
                process.StartInfo.Environment[key] = value;
            // The output must be read, otherwise the app blocks once the output buffer is full
            process.OutputDataReceived += (_, e) => KeepLast(lastOutput, e.Data);
            process.ErrorDataReceived += (_, e) => KeepLast(lastOutput, e.Data);
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            _started.Add(process);

            var stopwatch = Stopwatch.StartNew();
            while (!await IsRunningAsync(url))
            {
                if (process.HasExited || stopwatch.Elapsed > _startTimeout)
                {
                    Stop();
                    throw new InvalidOperationException(
                        $"{name} did not start on {url}. Last output:{Environment.NewLine}{string.Join(Environment.NewLine, lastOutput)}");
                }
                await Task.Delay(_pollInterval);
            }
            TestLog.Logger.Information("{App} started in {Seconds:0} s", name, stopwatch.Elapsed.TotalSeconds);
        }

        /// <summary>An app is running when it answers on its URL, with any status code.</summary>
        private static async Task<bool> IsRunningAsync(string url)
        {
            try
            {
                using var response = await _httpClient.GetAsync(url);
                return true;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                return false;
            }
        }

        /// <summary>The folder with Server and Client.</summary>
        public static string RepositoryRoot { get; } = FindRepositoryRoot();

        /// <summary>The folder with Server and Client, found from the build output of this test project.</summary>
        private static string FindRepositoryRoot()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "Server")) && Directory.Exists(Path.Combine(dir.FullName, "Client")))
                    return dir.FullName;
            }
            throw new InvalidOperationException($"No folder with 'Server' and 'Client' found above {AppContext.BaseDirectory}.");
        }

        /// <summary>Keeps only the last 30 lines an app wrote, to show them when the app does not start.</summary>
        private static void KeepLast(ConcurrentQueue<string> output, string? line)
        {
            if (line == null) return;
            output.Enqueue(line);
            while (output.Count > 30)
                output.TryDequeue(out _);
        }
    }
}
