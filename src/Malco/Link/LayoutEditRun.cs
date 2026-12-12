using System;
using System.Diagnostics;
using BwrApi.Client;
using BwrApi.Native;
using Malco.Diagnostics;
using Malco.Scene;
using Malco.Settings;
using Malco.Shell;

namespace Malco.Link
{
    internal sealed class LayoutEditRun
    {
        private static readonly TimeSpan FrameWait = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan MenuCloseLimit = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan MenuPoll = TimeSpan.FromMilliseconds(200);
        private const int BackgroundPollMs = 100;
        private static readonly BwrCommandBatch PauseCommand = new BwrCommandBatch().Pause();
        private static readonly BwrCommandBatch ResumeCommand = new BwrCommandBatch().Resume();

        private readonly GameLink _link;
        private readonly SettingsHub _hub;
        private readonly SceneBuilder _builder;
        private readonly SceneInput _input;
        private readonly BwrInput[] _inputs = new BwrInput[64];

        public LayoutEditRun(GameLink link, SettingsHub hub, SceneBuilder builder, SceneInput input)
        {
            _link = link;
            _hub = hub;
            _builder = builder;
            _input = input;
        }

        public void Run(BwrSession session, uint pid)
        {
            try
            {
                Edit(session, pid);
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                AppLog.Warn("layout edit failed: " + error.Status + " " + error.Message);
            }
        }

        private void Edit(BwrSession session, uint pid)
        {
            if (!WaitForMenusToClose(session, pid)) return;
            var editor = new LayoutEditor(_hub.Snapshot);
            var settings = new SceneSettings(true, editor.Layout());
            var sources = _builder.Sources(settings) | SceneBuilder.BaseSources;
            _link.Subscribe(session, sources);
            var shown = -1;
            var layoutShown = editor.LayoutVersion;
            _input.Editor = editor;
            var paused = false;
            AppLog.Info("layout edit started");
            try
            {
                session.InputCapture(BwrCaptureFlags.Keyboard | BwrCaptureFlags.Mouse, ReadOnlySpan<int>.Empty, BwrDrawResolution.Render);
                while (!_link.Stopping && editor.Result == LayoutEditResult.Editing && _link.State.Phase == LinkPhase.InMatch)
                {
                    session.RenderWait(FrameWait);
                    var fresh = session.Step(TimeSpan.Zero) && _link.ReadFrame(session, settings, sources);
                    if (!fresh) _link.FollowStage(session);
                    if (fresh && _input.MenuOpen)
                    {
                        editor.Cancel();
                        break;
                    }

                    if (fresh && !paused && !_input.Paused && !_input.Multiplayer && _link.State.Kind == MatchKind.Normal)
                        paused = Submit(session, PauseCommand, "pause");
                    editor.Resize(_input.RenderWidth, _input.RenderHeight, _input.ConsoleTop);
                    TakeInput(session, editor);
                    if (!Win32.IsForeground(pid))
                    {
                        _link.Pause(BackgroundPollMs);
                        continue;
                    }

                    if (layoutShown != editor.LayoutVersion)
                    {
                        layoutShown = editor.LayoutVersion;
                        settings = new SceneSettings(true, editor.Layout());
                    }

                    if (!fresh && shown == editor.Version) continue;
                    shown = editor.Version;
                    _input.Settings = settings;
                    _input.NowMs = Environment.TickCount64;
                    _link.Flush(session, _builder.Build(_input));
                    if (fresh) _link.ApplyTints();
                }
            }
            finally
            {
                _input.Editor = null;
                try
                {
                    session.InputCapture(BwrCaptureFlags.None, ReadOnlySpan<int>.Empty, BwrDrawResolution.Render);
                }
                finally
                {
                    if (paused) Submit(session, ResumeCommand, "resume");
                }
            }

            AppLog.Info("layout edit " + (editor.Result == LayoutEditResult.Done ? "done" : "cancelled"));
            if (editor.Result == LayoutEditResult.Done) _hub.Apply(editor.Edits());
        }

        private bool WaitForMenusToClose(BwrSession session, uint pid)
        {
            var started = Stopwatch.GetTimestamp();
            while (!_link.Stopping && _link.State.Phase == LinkPhase.InMatch)
            {
                if (_link.GameMenuOpen(session) == false) return true;
                if (Stopwatch.GetElapsedTime(started) > MenuCloseLimit)
                {
                    AppLog.Info("layout edit dropped: the game menu stayed open");
                    return false;
                }

                session.RenderWait(MenuPoll);
                _link.FollowStage(session);
            }

            return false;
        }

        private void TakeInput(BwrSession session, LayoutEditor editor)
        {
            int count;
            do
            {
                count = session.InputPoll(_inputs, out _);
                for (var index = 0; index < count; index++)
                {
                    if (_inputs[index].Kind == BwrInputKind.MouseMove && index + 1 < count && _inputs[index + 1].Kind == BwrInputKind.MouseMove) continue;
                    editor.Handle(in _inputs[index]);
                }
            }
            while (count == _inputs.Length);
        }

        private static bool Submit(BwrSession session, BwrCommandBatch command, string what)
        {
            try
            {
                session.Submit(command);
                return true;
            }
            catch (BwrException error) when (error.Status != BwrStatus.Gone)
            {
                AppLog.Warn("layout edit " + what + " failed: " + error.Status + " " + error.Message);
                return false;
            }
        }
    }
}
