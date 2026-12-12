using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using BwrApi.Client;
using BwrApi.Native;
using Malco.Diagnostics;
using Malco.Integration.Telemetry;
using Malco.Localization;
using Malco.Models;
using Malco.Panel;
using Malco.Scene;
using Malco.Settings;
using Malco.Shell;
using Malco.Telemetry;

namespace Malco.Link
{
    internal sealed class GameLink : IDisposable, IPanelLink
    {
        private static readonly TimeSpan AttachTimeout = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan StepTimeout = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan TintStepTimeout = TimeSpan.FromMilliseconds(20);
        private const int SearchIntervalMs = 1000;
        private const int RetryAfterFailureMs = 10000;
        private const int RestartAfterErrorMs = 2000;
        private const int MenuPollMs = 200;
        private const float UnexploredShade = 0.64f;

        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly Action<MatchState> _stateChanged;
        private readonly MalcoTelemetryIntegration _telemetry;
        private readonly GameResources _resources = new GameResources();
        private readonly MatchReader _reader = new MatchReader();
        private readonly UnexploredUnits _unexplored = new UnexploredUnits();
        private readonly GameStart _start;
        private readonly SceneInput _input = new SceneInput();
        private readonly LinkMetrics _metrics = new LinkMetrics();
        private readonly SceneBuilder _builder;
        private readonly SettingsHub _hub;
        private readonly PanelIconSource _icons = new PanelIconSource();
        private readonly PanelApp _app;
        private readonly SettingsScreen _screen;
        private readonly LayoutEditRun _edit;
        private PanelServer _panel;
        private volatile bool _editRequested;
        private volatile bool _stopping;
        private bool _screenParts;
        private volatile bool _attached;
        private volatile int _race;
        private long _noticeUntil;
        private string _notice;
        private double _noticeScale = 1d;
        private BwrSource _subscribed;
        private TintTable _tints;
        private SceneSettings _settings;
        private MatchState _state = MatchState.NoGame;
        private Thread _thread;
        private uint _reportedPid;
        private uint _lostPid;
        private readonly Dictionary<uint, long> _retryAt = new Dictionary<uint, long>();
        private BwrStatus? _drawFailure;
        private BwrStatus? _tintFailure;
        private bool _resend;

        public GameLink(SettingsHub hub, PanelApp app, Action<MatchState> stateChanged, MalcoTelemetryIntegration telemetry, GameStart start, bool settingsHotkey)
        {
            _start = start;
            _hub = hub;
            _app = app;
            _settings = hub.Current();
            _stateChanged = stateChanged;
            _telemetry = telemetry;
            _builder = new SceneBuilder(_resources);
            _screen = new SettingsScreen(this, settingsHotkey);
            _edit = new LayoutEditRun(this, hub, _builder, _input);
        }

        public MatchState State => Volatile.Read(ref _state);

        public bool CanOpenSettings => _attached && _screen.TabReady;

        public bool SettingsServerRunning => _panel != null;

        public bool Stopping => _stopping;

        internal bool ScreenParts => _screenParts;

        public Race Race => (Race)_race;

        public bool BeginLayoutEdit()
        {
            if (State.Phase != LinkPhase.InMatch) return false;
            _editRequested = true;
            _wake.Set();
            return true;
        }

        public void OpenSettingsInGame()
        {
            if (!CanOpenSettings) return;
            _screen.RequestOpen();
            _wake.Set();
        }

        public void SetScreenOpen(bool open)
        {
            _screen.SetOpen(open);
            _wake.Set();
        }

        public bool TakeOpenRequest() => _screen.TakeOpenRequest();

        public void Start()
        {
            try
            {
                _panel = new PanelServer(new PanelSite(_hub, _app, this));
            }
            catch (System.Net.Sockets.SocketException error)
            {
                AppLog.Warn("settings server could not start: " + error.Message);
            }

            _thread = new Thread(Run) { IsBackground = true, Name = "Malco game link" };
            _thread.Start();
        }

        public void UpdateSettings(SceneSettings settings)
        {
            Volatile.Write(ref _settings, settings);
            _wake.Set();
        }

        public void Dispose()
        {
            _stopping = true;
            _wake.Set();
            var stopped = _thread == null || _thread.Join(TimeSpan.FromSeconds(3));
            _panel?.Dispose();
            if (!stopped)
            {
                AppLog.Warn("game link did not stop within 3 s");
                return;
            }

            _telemetry.MatchEnded();
            _metrics.Flush(true);
        }

        private void Run()
        {
            while (!_stopping)
            {
                try
                {
                    Cycle();
                }
                catch (Exception error)
                {
                    AppLog.Error("game link cycle failed", error);
                    _telemetry.Error(TelemetryErrorKind.Other);
                    Move(_state.After(LinkEvent.AttachFailed, reason: FailureReason.Other));
                    Pause(RestartAfterErrorMs);
                }
            }
        }

        private void Cycle()
        {
            var games = BwrSession.Games();
            if (games.Length == 0)
            {
                _retryAt.Clear();
                Move(_state.After(LinkEvent.GameMissing));
                _start.GameMissing(Environment.TickCount64);
                Pause(SearchIntervalMs);
                return;
            }

            _start.GameSeen();

            if (!TryPickGame(games, out var game))
            {
                Pause(SearchIntervalMs);
                return;
            }

            if (game.Bits == 0)
            {
                Fail(game.Pid, game.Bits, TimeSpan.Zero, FailureReason.PrivilegeMismatch, "StarCraft process " + game.Pid + " cannot be queried from this process", null);
                return;
            }

            _icons.BuildOnce(game.Pid);
            if (_lostPid != game.Pid || _state.Phase != LinkPhase.InMatch) Move(_state.After(LinkEvent.GameFound));
            BwrSession session;
            var attachStarted = Stopwatch.GetTimestamp();
            try
            {
                session = BwrSession.Attach(game.Pid, AttachTimeout);
            }
            catch (BwrException error) when (error.Status == BwrStatus.Gone)
            {
                Move(_state.After(LinkEvent.GameGone));
                Pause(SearchIntervalMs);
                return;
            }
            catch (Exception error) when (error is BwrException || error is TimeoutException || error is BwrLibraryException)
            {
                if (error is BwrLibraryException) _telemetry.Error(TelemetryErrorKind.AbiMismatch);
                Fail(game.Pid, game.Bits, Stopwatch.GetElapsedTime(attachStarted), MatchState.Classify(error),
                    "attach to StarCraft process " + game.Pid + " failed: " + error.Message, error.Message);
                return;
            }

            _retryAt.Remove(game.Pid);
            ReportAttached(game, Stopwatch.GetElapsedTime(attachStarted));

            using (session)
            {
                try
                {
                    RunSession(session, game.Pid);
                }
                catch (BwrException error) when (error.Status == BwrStatus.Gone)
                {
                    Move(_state.After(LinkEvent.GameGone));
                }
                catch (BwrException error)
                {
                    AppLog.Warn("session on StarCraft process " + game.Pid + " ended: " + error.Status + " " + error.Message);
                    _lostPid = game.Pid;
                    Pause(RestartAfterErrorMs);
                }
                finally
                {
                    _tints = null;
                    _resend = false;
                    _drawFailure = null;
                    _tintFailure = null;
                    _resources.Detach();
                    _builder.Forget();
                    _reader.Reset();
                }
            }
        }

        private void RunSession(BwrSession session, uint pid)
        {
            _resources.Attach(session);
            _builder.Forget();
            _reader.Reset();
            _unexplored.Forget();
            _subscribed = BwrSource.None;
            var capabilities = session.Capabilities();
            _screenParts = (capabilities & BwrCapabilities.ScreenParts) != 0;
            _tints = _screenParts ? new TintTable(tints => session.TintSet(tints)) : null;
            _attached = true;
            using var proxyAnswer = new ProxyAnswer();
            try
            {
                _screen.Begin(session, capabilities, _panel == null ? null : _panel.BaseUrl + "tab.js");
                Follow(session, pid);
            }
            finally
            {
                _attached = false;
                _screen.End();
                _noticeUntil = 0;
                _race = 0;
            }
        }

        private void Follow(BwrSession session, uint pid)
        {
            ReadScreen(session);
            SceneSettings settings = null;
            var shown = BwrSource.None;
            while (!_stopping)
            {
                var redraw = false;
                _screen.Update(session, pid, _state);
                if (_editRequested)
                {
                    _editRequested = false;
                    _edit.Run(session, pid);
                    settings = null;
                    continue;
                }

                var current = Volatile.Read(ref _settings);
                if (!ReferenceEquals(current, settings))
                {
                    settings = current;
                    redraw = true;
                    ShadeUnexplored(session, settings);
                    shown = _builder.Sources(settings);
                    if (ShowsUnexplored(settings)) shown |= SceneBuilder.BaseSources | UnexploredUnits.Sources;
                }

                var sources = _telemetry.StartPending ? shown | SceneBuilder.BaseSources : shown;
                Subscribe(session, sources);
                if (sources == BwrSource.None)
                {
                    FollowStage(session);
                    Flush(session, MenuScene());
                    ClearTints();
                    Pause(MenuPollMs);
                    continue;
                }

                // Game frames come every 42 ms at the fastest speed, too seldom for a fade, so a fading tint steps on screen updates between them.
                var fading = _tints != null && _builder.TintsMoving;
                if (!session.Step(fading ? TimeSpan.Zero : StepTimeout))
                {
                    if (fading)
                    {
                        session.RenderWait(TintStepTimeout);
                        _input.NowMs = Environment.TickCount64;
                        Redraw(session, settings);
                        ApplyTints();
                    }
                    else if (FollowStage(session) != BwrStageKind.Match)
                    {
                        Flush(session, MenuScene());
                        Pause(MenuPollMs);
                    }
                    else if (redraw) Redraw(session, settings);
                    continue;
                }

                ReadAndDraw(session, settings, sources);
                _metrics.Flush();
            }

            Flush(session, _builder.Clear());
            ClearTints();
        }

        internal void Subscribe(BwrSession session, BwrSource sources)
        {
            if (sources == _subscribed) return;
            session.Subscribe(sources);
            _subscribed = sources;
        }

        private void ReadAndDraw(BwrSession session, SceneSettings settings, BwrSource sources)
        {
            var started = Stopwatch.GetTimestamp();
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            if (!ReadFrame(session, settings, sources))
            {
                if (_state.Phase == LinkPhase.Menu) Flush(session, MenuScene());
                return;
            }
            var readTicks = Stopwatch.GetTimestamp() - started;
            var modelBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            if (_input.Snapshot.IsInMatch) _telemetry.MatchReading(settings, _state.Kind, _input.Snapshot.Race);

            started = Stopwatch.GetTimestamp();
            allocated = GC.GetAllocatedBytesForCurrentThread();
            var changed = _builder.Build(_input);
            var buildTicks = Stopwatch.GetTimestamp() - started;
            var sceneBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            _metrics.Frame(readTicks, modelBytes, buildTicks, sceneBytes, _builder.Shapes.Count);
            Flush(session, changed);
            ApplyTints();
        }

        internal bool ReadFrame(BwrSession session, SceneSettings settings, BwrSource sources)
        {
            BwrFrameLease lease;
            try
            {
                if (!session.TryAcquire(out lease))
                {
                    Enter(session, _state.After(LinkEvent.MenuSeen));
                    return false;
                }
            }
            catch (BwrException error) when (error.Status == BwrStatus.Timeout)
            {
                return false;
            }

            bool read;
            using (lease)
            {
                Enter(session, _state.After(LinkEvent.MatchSeen, lease.Frame.MatchId, MatchReader.KindOf(in lease.Frame)));
                if (ShowsUnexplored(settings)) _unexplored.Show(session, in lease.Frame);
                _input.Settings = settings;
                _input.MatchId = lease.Frame.MatchId;
                _input.NowMs = Environment.TickCount64;
                read = _reader.Read(in lease.Frame, sources, _input);
            }

            if (!read) return false;
            _race = (int)_input.Snapshot.Race;
            return true;
        }

        private void Redraw(BwrSession session, SceneSettings settings)
        {
            if (!_input.Snapshot.IsInMatch) return;
            _input.Settings = settings;
            _input.NowMs = Environment.TickCount64;
            Flush(session, _builder.Build(_input));
        }

        internal void ApplyTints()
        {
            if (_tints == null) return;
            try
            {
                _tints.Apply(_builder.Tints(_input));
                _tintFailure = null;
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                TintFailed("tint", error);
            }
        }

        private bool ShowsUnexplored(SceneSettings settings) =>
            _screenParts && settings != null && settings.HudVisible && settings.Layout.ShowUnexploredTerrain;

        private void ShadeUnexplored(BwrSession session, SceneSettings settings)
        {
            if (!_screenParts) return;
            var shown = ShowsUnexplored(settings);
            if (!shown) _unexplored.Forget();
            try
            {
                session.UnexploredShade(shown ? UnexploredShade : 1f);
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                AppLog.Warn("unexplored shade failed: " + error.Status + " " + error.Message);
            }
        }

        private void ClearTints()
        {
            if (_tints == null) return;
            try
            {
                _tints.Clear();
                _tintFailure = null;
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                TintFailed("tint clear", error);
            }
        }

        private void TintFailed(string what, BwrException error)
        {
            if (error.Status is BwrStatus.Busy or BwrStatus.Timeout or BwrStatus.NotInGame) _tints.Forget();
            if (_tintFailure == error.Status) return;
            _tintFailure = error.Status;
            AppLog.Warn(what + " failed: " + error.Status + " " + error.Message);
            _telemetry.Error(TelemetryErrorKind.RenderFailed);
        }

        internal BwrStageKind FollowStage(BwrSession session)
        {
            var stage = session.Stage();
            if (stage.Stage == BwrStageKind.Match)
            {
                var kind = (stage.Flags & BwrStageFlags.Replay) != 0 ? MatchKind.Replay : MatchKind.Normal;
                var observed = _state.Phase == LinkPhase.InMatch && _state.MatchId == stage.MatchId ? _state.Kind : kind;
                Enter(session, _state.After(LinkEvent.MatchSeen, stage.MatchId, observed));
            }
            else
            {
                Enter(session, _state.After(LinkEvent.MenuSeen));
            }

            return stage.Stage;
        }

        private void Enter(BwrSession session, MatchState next)
        {
            if (ReferenceEquals(next, _state)) return;
            _reader.Reset();
            _input.Snapshot = new Models.GameSnapshot();
            _race = 0;
            _input.Lines = Array.Empty<Data.SpatialLine>();
            _input.SelectedUnits = Array.Empty<ulong>();
            _input.Targeted.Clear();
            ClearTints();
            Flush(session, _builder.Clear());
            Move(next);
        }

        private bool MenuScene()
        {
            if (_noticeUntil != 0 && Environment.TickCount64 < _noticeUntil)
            {
                return _builder.Notice(UiText.Get(_notice), _noticeScale);
            }

            _noticeUntil = 0;
            return _builder.Clear();
        }

        internal void ShowNotice(BwrSession session, string text, int milliseconds)
        {
            _notice = text;
            _noticeScale = MenuScale(session);
            _noticeUntil = Environment.TickCount64 + milliseconds;
        }

        // Before the first match no frame gives the render size, so it comes from the screen the game draws.
        private double MenuScale(BwrSession session)
        {
            if (_input.RenderWidth > 0) return SceneScale.For(_input.RenderWidth, _input.RenderHeight);
            var screen = ReadScreen(session);
            return SceneScale.For((int)(screen.RenderRight - screen.RenderLeft), (int)(screen.RenderBottom - screen.RenderTop));
        }

        // The first read starts the watch of the screen and fails until the game draws its next update.
        private BwrTargetRect ReadScreen(BwrSession session)
        {
            if (!_screenParts) return default;
            try
            {
                return session.TargetRead(BwrShapeTarget.Screen);
            }
            catch (BwrException error) when (error.Status == BwrStatus.Failed)
            {
                return default;
            }
        }

        internal bool? GameMenuOpen(BwrSession session)
        {
            if ((_subscribed & BwrSource.Viewport) == 0) Subscribe(session, _subscribed | BwrSource.Viewport);
            BwrFrameLease lease;
            try
            {
                if (!session.TryAcquire(out lease)) return null;
            }
            catch (BwrException error) when (error.Status == BwrStatus.Timeout)
            {
                return null;
            }

            using (lease)
            {
                if (lease.Frame.Viewport is not BwrViewport viewport || viewport.Rows == 0) return null;
                var open = viewport.MenuOpen[0];
                return open <= 1 ? open == 1 : null;
            }
        }

        private void Send(BwrSession session)
        {
            var started = Stopwatch.GetTimestamp();
            try
            {
                session.Draw(_builder.Shapes.Shapes, _builder.Shapes.Text, BwrDrawColors.Rgba, default, default, BwrDrawResolution.Render);
                _builder.MarkSent();
                _resend = false;
                _drawFailure = null;
                _metrics.Sent(Stopwatch.GetTimestamp() - started);
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                _resend = true;
                if (_drawFailure != error.Status)
                {
                    _drawFailure = error.Status;
                    AppLog.Warn("draw failed: " + error.Status + " " + error.Message);
                    _telemetry.Error(TelemetryErrorKind.RenderFailed);
                }

                if (error.Status == BwrStatus.Invalid) Pause(RestartAfterErrorMs);
            }
        }

        internal void Flush(BwrSession session, bool changed)
        {
            if (changed || _resend) Send(session);
        }

        private bool TryPickGame(BwrRunningGame[] games, out BwrRunningGame pick)
        {
            var now = Environment.TickCount64;
            var stale = new List<uint>();
            foreach (var pid in _retryAt.Keys)
            {
                if (Array.FindIndex(games, candidate => candidate.Pid == pid) < 0) stale.Add(pid);
            }

            foreach (var pid in stale) _retryAt.Remove(pid);
            foreach (var candidate in games)
            {
                if (_retryAt.TryGetValue(candidate.Pid, out var at) && at > now) continue;
                pick = candidate;
                return true;
            }

            pick = default;
            return false;
        }

        private void ReportAttached(BwrRunningGame game, TimeSpan elapsed)
        {
            if (_lostPid == game.Pid)
            {
                _lostPid = 0;
                _telemetry.Error(TelemetryErrorKind.ReconnectedAfterDisconnect);
            }

            if (_reportedPid == game.Pid) return;
            _reportedPid = game.Pid;
            _telemetry.Attached(game.Bits, elapsed);
        }

        private void Fail(uint pid, uint bits, TimeSpan elapsed, FailureReason reason, string detail, string message)
        {
            AppLog.Warn(detail);
            _telemetry.AttachFailed(pid, bits, elapsed, reason, message);
            Move(_state.After(LinkEvent.AttachFailed, reason: reason));
            _retryAt[pid] = Environment.TickCount64 + RetryAfterFailureMs;
        }

        private void Move(MatchState next)
        {
            if (ReferenceEquals(next, _state)) return;
            var previous = _state;
            Volatile.Write(ref _state, next);
            TrackMatch(previous, next);
            AppLog.Info("state " + next.Phase + (next.Phase == LinkPhase.InMatch ? " " + next.MatchId + " " + next.Kind : string.Empty) +
                        (next.Phase == LinkPhase.Failed ? " " + next.Reason : string.Empty));
            try
            {
                _stateChanged(next);
            }
            catch (Exception error)
            {
                AppLog.Error("state listener failed", error);
            }
        }

        private void TrackMatch(MatchState previous, MatchState next)
        {
            if (next.Phase == LinkPhase.NoGame) _reportedPid = 0;
            var wasMatch = previous.Phase == LinkPhase.InMatch;
            var isMatch = next.Phase == LinkPhase.InMatch;
            var sameMatch = wasMatch && isMatch && previous.MatchId == next.MatchId;
            if (wasMatch && !sameMatch) _telemetry.MatchEnded();
            if (isMatch && !sameMatch) _telemetry.MatchBegan();
        }

        internal void Pause(int milliseconds)
        {
            if (!_stopping) _wake.WaitOne(milliseconds);
        }
    }
}
