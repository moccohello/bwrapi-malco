using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Malco.Updates
{
    internal sealed class NextLauncher
    {
        public NextLauncher(Uri url, long length, string sha256)
        {
            Url = url;
            Length = length;
            Sha256 = sha256;
        }

        public Uri Url { get; }
        public long Length { get; }
        public string Sha256 { get; }
    }

    // The signed release names the next launcher (launcher\next-launcher.json) but does not carry it,
    // so it stays within the size limits of every installed launcher. Any failure keeps the old
    // launcher and this release runs as the HUD; the next start tries again.
    internal static class LauncherHandoff
    {
        private const string LauncherName = "Malco.Launcher.exe";
        private const string DescriptionName = "next-launcher.json";
        private static readonly TimeSpan LauncherExitWait = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(2);

        public static NextLauncher FindNextLauncher(string installDirectory)
        {
            try
            {
                var next = ReadDescription(Path.Combine(AppContext.BaseDirectory, "launcher", DescriptionName));
                return next != null && !Matches(Path.Combine(installDirectory, LauncherName), next) ? next : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException ||
                                       ex is InvalidOperationException || ex is FormatException ||
                                       ex is System.Collections.Generic.KeyNotFoundException)
            {
                return null;
            }
        }

        internal static NextLauncher ReadDescription(string path)
        {
            if (!File.Exists(path)) return null;
            using (var document = JsonDocument.Parse(File.ReadAllBytes(path)))
            {
                var root = document.RootElement;
                return new NextLauncher(
                    new Uri(root.GetProperty("url").GetString(), UriKind.Absolute),
                    root.GetProperty("length").GetInt64(),
                    root.GetProperty("sha256").GetString());
            }
        }

        internal static bool TryReplaceLauncher(
            string installDirectory,
            NextLauncher next,
            int launcherProcessId,
            long launcherStartTimeUtcTicks,
            HttpMessageHandler handler = null)
        {
            var launcher = Path.Combine(installDirectory, LauncherName);
            var update = launcher + ".update";
            try
            {
                DownloadAsync(next, update, handler).GetAwaiter().GetResult();
                if (!Matches(update, next)) return false;
                if (!WaitForLauncherExit(launcherProcessId, launcherStartTimeUtcTicks)) return false;
                File.Replace(update, launcher, launcher + ".previous");
                TryDelete(launcher + ".previous");
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is HttpRequestException || ex is OperationCanceledException)
            {
                return false;
            }
            finally
            {
                TryDelete(update);
            }
        }

        public static void StartLauncher(string installDirectory)
        {
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(installDirectory, LauncherName))
                {
                    UseShellExecute = false,
                    WorkingDirectory = installDirectory
                })?.Dispose();
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
            {
            }
        }

        private static async Task DownloadAsync(NextLauncher next, string path, HttpMessageHandler handler)
        {
            using (var cancellation = new CancellationTokenSource(DownloadTimeout))
            using (var client = handler == null ? new HttpClient() : new HttpClient(handler, false))
            using (var response = await client.GetAsync(next.Url, HttpCompletionOption.ResponseHeadersRead, cancellation.Token)
                       .ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                using (var input = await response.Content.ReadAsStreamAsync(cancellation.Token).ConfigureAwait(false))
                using (var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[81920];
                    long total = 0;
                    int read;
                    while ((read = await input.ReadAsync(buffer, cancellation.Token).ConfigureAwait(false)) > 0)
                    {
                        total += read;
                        if (total > next.Length) throw new IOException("The next launcher is longer than the release declares.");
                        await output.WriteAsync(buffer.AsMemory(0, read), cancellation.Token).ConfigureAwait(false);
                    }
                }
            }
        }

        private static bool Matches(string path, NextLauncher next)
        {
            if (!File.Exists(path) || new FileInfo(path).Length != next.Length) return false;
            using (var stream = File.OpenRead(path))
            {
                return string.Equals(Convert.ToHexString(SHA256.HashData(stream)), next.Sha256, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static bool WaitForLauncherExit(int processId, long startTimeUtcTicks)
        {
            Process process;
            try
            {
                process = Process.GetProcessById(processId);
            }
            catch (ArgumentException)
            {
                return true;
            }
            using (process)
            {
                try
                {
                    if (process.StartTime.ToUniversalTime().Ticks != startTimeUtcTicks) return true;
                    return process.WaitForExit((int)LauncherExitWait.TotalMilliseconds);
                }
                catch (InvalidOperationException)
                {
                    return true;
                }
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }
    }
}
