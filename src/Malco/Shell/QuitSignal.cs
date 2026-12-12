using System;
using System.Diagnostics;
using System.Threading;

namespace Malco.Shell
{
    internal enum QuitResult
    {
        Stopped = 0,
        NotRunning = 2,
        StillRunning = 3,
        Refused = 5
    }

    internal sealed class QuitSignal : IDisposable
    {
        // The launcher and the installer wait on this mutex by name.
        public const string InstanceMutexName = @"Local\Malco.Desktop.SingleInstance.v1";
        private const string EventName = @"Local\Malco.Desktop.Quit.v1";
        private static readonly TimeSpan ExitWait = TimeSpan.FromSeconds(10);

        private readonly EventWaitHandle _signal = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        private readonly RegisteredWaitHandle _wait;

        public QuitSignal(Action quit)
        {
            _wait = ThreadPool.RegisterWaitForSingleObject(_signal, (_, _) => quit(), null, Timeout.Infinite, true);
        }

        public void Dispose()
        {
            _wait.Unregister(null);
            _signal.Dispose();
        }

        public static QuitResult Request()
        {
            if (!IsRunning()) return QuitResult.NotRunning;
            try
            {
                if (!EventWaitHandle.TryOpenExisting(EventName, out var signal)) return QuitResult.Refused;
                using (signal) signal.Set();
            }
            catch (UnauthorizedAccessException)
            {
                return QuitResult.Refused;
            }

            var started = Stopwatch.GetTimestamp();
            while (IsRunning())
            {
                if (Stopwatch.GetElapsedTime(started) > ExitWait) return QuitResult.StillRunning;
                Thread.Sleep(100);
            }

            return QuitResult.Stopped;
        }

        private static bool IsRunning()
        {
            try
            {
                if (!Mutex.TryOpenExisting(InstanceMutexName, out var mutex)) return false;
                mutex.Dispose();
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }
    }
}
