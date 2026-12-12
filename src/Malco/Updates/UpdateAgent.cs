using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Malco.Diagnostics;
using Malco.Link;

namespace Malco.Updates
{
    internal enum UpdateKind
    {
        None,
        Optional,
        Required
    }

    internal sealed class UpdateStatus
    {
        public static readonly UpdateStatus None = new UpdateStatus(UpdateKind.None, string.Empty);

        public UpdateStatus(UpdateKind kind, string version)
        {
            Kind = kind;
            Version = version;
        }

        public UpdateKind Kind { get; }
        public string Version { get; }
    }

    internal static class LauncherCheck
    {
        public const int UpToDate = 0;
        public const int OptionalUpdate = 10;
        public const int RequiredUpdate = 11;
        public const int Failed = 20;

        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

        public static UpdateStatus Run(string launcherPath)
        {
            var start = new ProcessStartInfo(launcherPath, "--check")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            using var process = Process.Start(start);
            if (process == null) return null;
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(Timeout))
            {
                try { process.Kill(); }
                catch (InvalidOperationException) { }
                return null;
            }

            return Interpret(process.ExitCode, output.GetAwaiter().GetResult());
        }

        internal static UpdateStatus Interpret(int exitCode, string output)
        {
            var version = (output ?? string.Empty).Trim();
            var line = version.IndexOf('\n');
            if (line >= 0) version = version.Substring(0, line).Trim();
            switch (exitCode)
            {
                case UpToDate: return UpdateStatus.None;
                case OptionalUpdate: return new UpdateStatus(UpdateKind.Optional, version);
                case RequiredUpdate: return new UpdateStatus(UpdateKind.Required, version);
                default: return null;
            }
        }

        public static bool StartLauncher(string launcherPath, string argument)
        {
            try
            {
                var start = new ProcessStartInfo(launcherPath) { UseShellExecute = false };
                if (!string.IsNullOrEmpty(argument)) start.ArgumentList.Add(argument);
                using var process = Process.Start(start);
                return process != null;
            }
            catch (Exception error) when (error is Win32Exception || error is InvalidOperationException || error is IOException)
            {
                AppLog.Error("could not start the launcher " + argument, error);
                return false;
            }
        }
    }

    internal sealed class UpdateAgent : IDisposable
    {
        private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(90);
        private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(4);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan MatchRetryInterval = TimeSpan.FromMinutes(1);
        private const int IdleSecondsBeforeApply = 8;

        private readonly string _launcherPath;
        private readonly Func<MatchState> _state;
        private readonly Action<UpdateStatus> _published;
        private readonly Action _applyRequested;
        private readonly ManualResetEvent _stop = new ManualResetEvent(false);
        private Thread _thread;

        public UpdateAgent(string launcherPath, Func<MatchState> state, Action<UpdateStatus> published, Action applyRequested)
        {
            _launcherPath = launcherPath;
            _state = state;
            _published = published;
            _applyRequested = applyRequested;
        }

        public void Start()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "Malco update check" };
            _thread.Start();
        }

        public void Dispose()
        {
            _stop.Set();
            if (_thread == null || _thread.Join(TimeSpan.FromSeconds(3))) _stop.Dispose();
        }

        private void Run()
        {
            var wait = FirstCheckDelay;
            while (!_stop.WaitOne(wait))
            {
                if (InMatch())
                {
                    wait = MatchRetryInterval;
                    continue;
                }

                UpdateStatus status = null;
                try
                {
                    status = LauncherCheck.Run(_launcherPath);
                }
                catch (Exception error) when (error is Win32Exception || error is InvalidOperationException || error is IOException)
                {
                    AppLog.Warn("update check could not run: " + error.Message);
                }

                if (status == null)
                {
                    wait = RetryInterval;
                    continue;
                }

                _published(status);
                wait = CheckInterval;
                if (status.Kind == UpdateKind.Required && WaitForIdle())
                {
                    _applyRequested();
                    return;
                }
            }
        }

        private bool WaitForIdle()
        {
            var idle = 0;
            while (!_stop.WaitOne(1000))
            {
                idle = InMatch() ? 0 : idle + 1;
                if (idle >= IdleSecondsBeforeApply) return true;
            }

            return false;
        }

        private bool InMatch() => _state().Phase == LinkPhase.InMatch;
    }
}
