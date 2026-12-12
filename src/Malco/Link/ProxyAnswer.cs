using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Malco.Diagnostics;
using Malco.Shell;

namespace Malco.Link
{
    // With Windows set to search for proxy settings, the game's web engine asks Windows for the proxy script of http://wpad/wpad.dat
    // before a page. Windows remembers a failed fetch for a while; the ask after that waits seconds for the name lookup, and the
    // page with it. Asking here first leaves the game an answer that is ready.
    internal sealed class ProxyAnswer : IDisposable
    {
        private const string ScriptUrl = "http://wpad/wpad.dat";
        private const string PageUrl = "http://127.0.0.1/";
        private static readonly TimeSpan AskEvery = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan SlowAnswer = TimeSpan.FromSeconds(1);

        private readonly Timer _timer;
        private int _asking;

        public ProxyAnswer()
        {
            _timer = new Timer(_ => Ask(), null, TimeSpan.Zero, AskEvery);
        }

        public void Dispose() => _timer.Dispose();

        private void Ask()
        {
            if (Interlocked.Exchange(ref _asking, 1) != 0) return;
            try
            {
                if (!WindowsSearchesForSettings()) return;
                var session = Win32.WinHttpOpen(null, Win32.WinHttpAccessNoProxy, IntPtr.Zero, IntPtr.Zero, 0);
                if (session == IntPtr.Zero) return;
                var options = new Win32.WinHttpAutoProxyOptions { Flags = Win32.WinHttpAutoProxyConfigUrl, AutoConfigUrl = ScriptUrl };
                var started = Stopwatch.GetTimestamp();
                if (Win32.WinHttpGetProxyForUrl(session, PageUrl, ref options, out var info))
                {
                    Win32.GlobalFree(info.Proxy);
                    Win32.GlobalFree(info.ProxyBypass);
                }

                var waited = Stopwatch.GetElapsedTime(started);
                if (waited >= SlowAnswer) AppLog.Info("proxy script lookup took " + waited.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms");

                Win32.WinHttpCloseHandle(session);
            }
            finally
            {
                Volatile.Write(ref _asking, 0);
            }
        }

        private static bool WindowsSearchesForSettings()
        {
            if (!Win32.WinHttpGetIEProxyConfigForCurrentUser(out var config)) return false;
            Win32.GlobalFree(config.AutoConfigUrl);
            Win32.GlobalFree(config.Proxy);
            Win32.GlobalFree(config.ProxyBypass);
            return config.AutoDetect;
        }
    }
}
