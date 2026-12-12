using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using BwrApi.Client;
using BwrApi.Native;
using Malco.Diagnostics;
using Malco.Shell;

namespace Malco.Link
{
    internal sealed class SettingsScreen
    {
        private const string Panel = "OptionsPanel";
        private const string OptionsScreen = "IDD_OPTIONS_POPUP";
        private static readonly int[] RatingImages = { 1, 2 };
        private static readonly HashSet<string> MenuScreensWithOptions = new HashSet<string>(StringComparer.Ordinal) { "MainMenu" };
        private const string NoticeText = "Malco settings cannot open on this screen. Open them from the main menu or in a match.";
        private const int NoticeMs = 2500;
        private const string GreetingText = "Malco is on. Settings: Ctrl+Shift+F8";
        private const int GreetingMs = 4000;
        private const uint EscapeKey = 0x1B;
        private const uint OptionsKey = 0x4F;
        private const int NoChange = -1;
        private const int CheckMs = 200;
        private const int OpenTabWindowMs = 10000;
        private static readonly TimeSpan OwnCloseWait = TimeSpan.FromMilliseconds(150);
        private static readonly TimeSpan OptionsOpenLimit = TimeSpan.FromSeconds(1);

        private readonly GameLink _link;
        private readonly bool _hotkey;
        private volatile bool _openRequested;
        private volatile bool _returnOnClose;
        private long _openTabUntil;
        private long _openAskedAt;
        private int _change = NoChange;
        private bool _chromeHidden;
        private long _checkAt;
        private uint _greetedPid;

        public SettingsScreen(GameLink link, bool hotkey)
        {
            _link = link;
            _hotkey = hotkey;
        }

        public bool TabReady { get; private set; }

        public void RequestOpen()
        {
            Interlocked.Exchange(ref _openAskedAt, Stopwatch.GetTimestamp());
            _openRequested = true;
        }

        public void SetOpen(bool open) => Volatile.Write(ref _change, open ? 1 : 0);

        public bool TakeOpenRequest()
        {
            if (Interlocked.Exchange(ref _openTabUntil, 0) <= Environment.TickCount64) return false;
            _returnOnClose = true;
            var asked = Interlocked.Exchange(ref _openAskedAt, 0);
            if (asked != 0) AppLog.Info("settings tab asked to open " + Since(asked) + "ms after the hotkey");
            return true;
        }

        public void Begin(BwrSession session, BwrCapabilities capabilities, string tabUrl)
        {
            if (tabUrl == null) return;
            if ((capabilities & BwrCapabilities.PanelHtml) == 0)
            {
                AppLog.Info("this game cannot take the settings tab");
                return;
            }

            try
            {
                session.PanelHtmlSet(Panel, "<script async src=\"" + tabUrl + "\"></script>");
                TabReady = true;
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                Failed("adding the settings tab", error);
            }
        }

        public void End()
        {
            TabReady = false;
            _chromeHidden = false;
            _returnOnClose = false;
        }

        public void Update(BwrSession session, uint pid, MatchState state)
        {
            try
            {
                Follow(session);
                if (_hotkey && TabReady && state.Phase == LinkPhase.Menu && _greetedPid != pid && OpenScreens(session).Overlaps(MenuScreensWithOptions))
                {
                    _greetedPid = pid;
                    _link.ShowNotice(session, GreetingText, GreetingMs);
                }

                if (!_openRequested) return;
                _openRequested = false;
                Open(session, state);
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                Failed("settings screen", error);
            }
        }

        private static void Failed(string what, BwrException error) =>
            AppLog.Warn(what + " failed: " + error.Status + " " + error.Message);

        private void Follow(BwrSession session)
        {
            var change = Interlocked.Exchange(ref _change, NoChange);
            var now = Environment.TickCount64;
            if (change != NoChange)
            {
                HideChrome(session, change == 1);
                if (change == 0 && _returnOnClose)
                {
                    _returnOnClose = false;
                    if (!WaitForOptions(session, false, OwnCloseWait)) session.Key(EscapeKey, BwrKeyAction.Press);
                }

                _checkAt = Environment.TickCount64 + CheckMs;
                return;
            }

            if (!_chromeHidden || now < _checkAt) return;
            _checkAt = now + CheckMs;
            if (OptionsOpen(session)) return;
            HideChrome(session, false);
            _returnOnClose = false;
        }

        private void Open(BwrSession session, MatchState state)
        {
            if (state.Phase != LinkPhase.InMatch && state.Phase != LinkPhase.Menu) return;
            var asked = Volatile.Read(ref _openAskedAt);
            var screens = OpenScreens(session);
            if (screens.Contains(OptionsScreen))
            {
                session.Key(Win32.VkF8, BwrKeyAction.Press | BwrKeyAction.Control | BwrKeyAction.Shift);
                return;
            }

            // The main menu takes the letter of its settings button; a match takes the game's own settings chord.
            var inMatch = state.Phase == LinkPhase.InMatch;
            if (!inMatch && (screens.Count == 0 || !screens.IsSubsetOf(MenuScreensWithOptions)))
            {
                AppLog.Info("settings not opened on menu screens " + string.Join(",", screens));
                _link.ShowNotice(session, NoticeText, NoticeMs);
                return;
            }

            Interlocked.Exchange(ref _openTabUntil, Environment.TickCount64 + OpenTabWindowMs);
            HideChrome(session, true);
            session.Key(OptionsKey, inMatch ? BwrKeyAction.Press | BwrKeyAction.Alt : BwrKeyAction.Press);
            var opened = WaitForOptions(session, true, OptionsOpenLimit);
            _checkAt = Environment.TickCount64 + CheckMs;
            AppLog.Info((opened ? "settings screen opened " : "settings screen did not open ") + Since(asked) + "ms after the hotkey");
        }

        // A hidden menu screen stays hidden when it opens later, so the rating pictures never show on the settings page.
        private void HideChrome(BwrSession session, bool hidden)
        {
            if (_chromeHidden == hidden) return;
            _chromeHidden = hidden;
            if (_link.ScreenParts) session.UiHide(hidden ? BwrPart.MenuButton : BwrPart.None);

            foreach (var id in RatingImages) session.MenuHide(OptionsScreen, id, hidden);
        }

        private bool WaitForOptions(BwrSession session, bool open, TimeSpan limit) =>
            WaitUntil(session, () => OptionsOpen(session) == open, limit);

        private bool WaitUntil(BwrSession session, Func<bool> done, TimeSpan limit)
        {
            var started = Stopwatch.GetTimestamp();
            while (!_link.Stopping)
            {
                if (done()) return true;
                var left = limit - Stopwatch.GetElapsedTime(started);
                if (left <= TimeSpan.Zero) return false;
                session.RenderWait(left);
            }

            return false;
        }

        private static bool OptionsOpen(BwrSession session) => OpenScreens(session).Contains(OptionsScreen);

        private static HashSet<string> OpenScreens(BwrSession session)
        {
            var screens = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in session.MenuRead())
            {
                if ((row.Flags & BwrMenuFlags.Screen) != 0) screens.Add(row.ControlText());
            }

            return screens;
        }

        private static string Since(long at) =>
            at == 0 ? "?" : Stopwatch.GetElapsedTime(at).TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture);
    }
}
