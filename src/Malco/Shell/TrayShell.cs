using System;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Malco.Configuration.Models;
using Malco.Diagnostics;
using Malco.Link;
using Malco.Localization;
using Malco.Panel;
using Malco.Settings;
using Malco.Settings.Contracts;
using Malco.Updates;

namespace Malco.Shell
{
    internal sealed class TrayShell : IDisposable
    {
        private const string WindowClassName = "Malco.Tray";
        private const uint StateMessage = Win32.WmApp + 1;
        private const uint QuitMessage = Win32.WmApp + 2;
        private const uint TrayMessage = Win32.WmApp + 3;
        private const uint UpdateMessage = Win32.WmApp + 4;
        private const uint ApplyMessage = Win32.WmApp + 5;
        private const int HotkeyId = 1;
        private const int HudCommand = 1;
        private const int QuitCommand = 2;
        private const int UpdateCommand = 3;
        private const int StartCommand = 4;
        private const int SettingsCommand = 5;
        private const int FeatureCommand = 100;

        private static readonly PanelFeature[] Features = PanelCatalog.All.Where(feature => feature.Switch != null).ToArray();

        private readonly SettingsHub _settings;
        private readonly string _version;
        private readonly string _launcherPath;
        private readonly Win32.WindowProcedure _procedure;
        private readonly uint _taskbarCreated;
        private GameLink _link;
        private IntPtr _window;
        private IntPtr _icon;
        private bool _ownsIcon;
        private bool _iconAdded;
        private bool _hotkeyRegistered;
        private bool _menuOpen;
        private MatchState _state = MatchState.NoGame;
        private UpdateStatus _update = UpdateStatus.None;
        private string _notifiedUpdate = string.Empty;
        private bool _notifiedRestart;
        private volatile bool _quitting;

        public TrayShell(SettingsHub settings, string version, string launcherPath)
        {
            _settings = settings;
            _version = version;
            _launcherPath = launcherPath;
            _procedure = Procedure;
            _taskbarCreated = Win32.RegisterWindowMessage("TaskbarCreated");
            var instance = Win32.GetModuleHandle(null);
            var windowClass = new Win32.WindowClass
            {
                Size = (uint)Marshal.SizeOf<Win32.WindowClass>(),
                Procedure = Marshal.GetFunctionPointerForDelegate(_procedure),
                Instance = instance,
                ClassName = WindowClassName,
            };
            Win32.RegisterClassEx(ref windowClass);
            _window = Win32.CreateWindowEx(0, WindowClassName, "Malco", Win32.WsPopup, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
            if (_window == IntPtr.Zero) throw new InvalidOperationException("The Malco message window could not be created (" + Marshal.GetLastWin32Error() + ").");
            LoadIcon();
            AddIcon();
            _hotkeyRegistered = Win32.RegisterHotKey(_window, HotkeyId, Win32.ModControl | Win32.ModShift | Win32.ModNoRepeat, Win32.VkF8);
            if (!_hotkeyRegistered) AppLog.Warn("Ctrl+Shift+F8 could not be registered (" + Marshal.GetLastWin32Error() + ")");
        }

        public bool SettingsHotkey => _hotkeyRegistered;

        public UpdateStatus Update => Volatile.Read(ref _update);

        public void ShowState(MatchState state)
        {
            Volatile.Write(ref _state, state);
            Win32.PostMessage(_window, StateMessage, IntPtr.Zero, IntPtr.Zero);
        }

        public void ShowUpdate(UpdateStatus status)
        {
            Volatile.Write(ref _update, status);
            Win32.PostMessage(_window, UpdateMessage, IntPtr.Zero, IntPtr.Zero);
        }

        public void RequestApply() => Win32.PostMessage(_window, ApplyMessage, IntPtr.Zero, IntPtr.Zero);

        public void RequestQuit()
        {
            _quitting = true;
            Win32.PostMessage(_window, QuitMessage, IntPtr.Zero, IntPtr.Zero);
        }

        public void Run(GameLink link)
        {
            _link = link;
            while (!_quitting && Win32.GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                Win32.TranslateMessage(ref message);
                Win32.DispatchMessage(ref message);
            }

            RemoveIcon();
        }

        public void Dispose()
        {
            _quitting = true;
            if (_hotkeyRegistered) Win32.UnregisterHotKey(_window, HotkeyId);
            RemoveIcon();
            if (_ownsIcon) Win32.DestroyIcon(_icon);
            if (_window != IntPtr.Zero) Win32.DestroyWindow(_window);
            _window = IntPtr.Zero;
        }

        private IntPtr Procedure(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                switch (message)
                {
                    case StateMessage:
                        UpdateTip();
                        NotifyRestart();
                        return IntPtr.Zero;
                    case QuitMessage:
                        Quit();
                        return IntPtr.Zero;
                    case UpdateMessage:
                        UpdateTip();
                        NotifyUpdate();
                        return IntPtr.Zero;
                    case ApplyMessage:
                        ApplyUpdate();
                        return IntPtr.Zero;
                    case Win32.WmHotkey:
                        if (wParam.ToInt32() == HotkeyId) _link?.OpenSettingsInGame();
                        return IntPtr.Zero;
                    case TrayMessage:
                        var trayEvent = (uint)(lParam.ToInt64() & 0xFFFF);
                        if (!_menuOpen && !_quitting && (trayEvent == Win32.WmContextMenu || trayEvent == Win32.NinSelect || trayEvent == Win32.NinKeySelect))
                        {
                            ShowMenu();
                        }
                        return IntPtr.Zero;
                }

                if (message == _taskbarCreated && _taskbarCreated != 0)
                {
                    _iconAdded = false;
                    AddIcon();
                    return IntPtr.Zero;
                }
            }
            catch (Exception error)
            {
                AppLog.Error("tray message " + message + " failed", error);
            }

            return Win32.DefWindowProc(window, message, wParam, lParam);
        }

        private void ShowMenu()
        {
            var snapshot = _settings.Snapshot;
            var hudVisible = _settings.HudVisible;
            var menu = Win32.CreatePopupMenu();
            _menuOpen = true;
            try
            {
                if (_link?.CanOpenSettings == true)
                {
                    Win32.AppendMenu(menu, Win32.MfString, (UIntPtr)SettingsCommand, UiText.Get("Malco settings") + (_hotkeyRegistered ? "	Ctrl+Shift+F8" : string.Empty));
                }
                else
                {
                    var reason = _link?.SettingsServerRunning == false ? "Malco settings (could not start)" : "Malco settings (available while StarCraft runs)";
                    Win32.AppendMenu(menu, Win32.MfString | Win32.MfGrayed, UIntPtr.Zero, UiText.Get(reason));
                }

                Win32.AppendMenu(menu, Win32.MfString | (hudVisible ? Win32.MfChecked : 0), (UIntPtr)HudCommand, UiText.Get("Show HUD"));
                var displays = Win32.CreatePopupMenu();
                for (var i = 0; i < Features.Length; i++)
                {
                    var feature = Features[i];
                    if (i > 0 && feature.Category != Features[i - 1].Category) Win32.AppendMenu(displays, Win32.MfSeparator, UIntPtr.Zero, null);
                    var flags = Win32.MfString | (feature.IsOn(snapshot) ? Win32.MfChecked : 0) | (hudVisible ? 0 : Win32.MfGrayed);
                    Win32.AppendMenu(displays, flags, (UIntPtr)(FeatureCommand + i), UiText.Get(feature.Title));
                }
                Win32.AppendMenu(menu, Win32.MfString | Win32.MfPopup, (UIntPtr)(ulong)displays.ToInt64(), UiText.Get("Displays"));
                Win32.AppendMenu(menu, Win32.MfString | (snapshot.StartStarCraft ? Win32.MfChecked : 0), (UIntPtr)StartCommand, UiText.Get("Start StarCraft with Malco"));

                var update = Volatile.Read(ref _update);
                if (update.Kind != UpdateKind.None) Win32.AppendMenu(menu, Win32.MfSeparator, UIntPtr.Zero, null);
                if (update.Kind == UpdateKind.Required)
                {
                    Win32.AppendMenu(menu, Win32.MfString | Win32.MfGrayed, UIntPtr.Zero, UiText.Get("A required update is available. It installs after the match"));
                }
                else if (update.Kind == UpdateKind.Optional)
                {
                    Win32.AppendMenu(menu, Win32.MfString, (UIntPtr)UpdateCommand, string.Format(UiText.Get("Install update ({0})"), update.Version));
                }

                Win32.AppendMenu(menu, Win32.MfSeparator, UIntPtr.Zero, null);
                Win32.AppendMenu(menu, Win32.MfString, (UIntPtr)QuitCommand, UiText.Get("Quit Malco"));

                Win32.GetCursorPos(out var point);
                Win32.SetForegroundWindow(_window);
                var command = Win32.TrackPopupMenuEx(menu, Win32.TpmRightButton | Win32.TpmReturnCmd | Win32.TpmNoNotify | Win32.TpmBottomAlign, point.X, point.Y, _window, IntPtr.Zero);
                Win32.PostMessage(_window, Win32.WmNull, IntPtr.Zero, IntPtr.Zero);
                if (!_quitting) Execute(command, snapshot);
            }
            finally
            {
                _menuOpen = false;
                Win32.DestroyMenu(menu);
            }
        }

        private void Execute(int command, HudLayoutSnapshot snapshot)
        {
            if (command == HudCommand)
            {
                ToggleHud();
            }
            else if (command == QuitCommand)
            {
                Quit();
            }
            else if (command == UpdateCommand)
            {
                ApplyUpdate();
            }
            else if (command == StartCommand)
            {
                _settings.Apply(SettingsEdit.SetStarCraftStart(!snapshot.StartStarCraft));
            }
            else if (command == SettingsCommand)
            {
                _link?.OpenSettingsInGame();
            }
            else if (command >= FeatureCommand && command - FeatureCommand < Features.Length)
            {
                var feature = Features[command - FeatureCommand];
                _settings.Apply(feature.Switch(!feature.IsOn(snapshot)));
            }
        }

        private void ToggleHud() => _settings.SetHudVisible(!_settings.HudVisible);

        private void ApplyUpdate()
        {
            if (_launcherPath == null || !LauncherCheck.StartLauncher(_launcherPath, "--apply-update")) return;
            Quit();
        }

        private void NotifyUpdate()
        {
            var update = Volatile.Read(ref _update);
            if (update.Kind == UpdateKind.None) return;
            var key = update.Kind + ":" + update.Version;
            if (key == _notifiedUpdate) return;
            _notifiedUpdate = key;
            if (update.Kind == UpdateKind.Required)
            {
                var inMatch = Volatile.Read(ref _state).Phase == LinkPhase.InMatch;
                ShowBalloon(UiText.Get("Malco required update"), UiText.Get(inMatch ? "It installs after the match." : "Installation starts shortly."));
            }
            else
            {
                ShowBalloon("Malco " + update.Version, UiText.Get("An update is available. Install it from the tray menu."));
            }
        }

        private void NotifyRestart()
        {
            var state = Volatile.Read(ref _state);
            if (state.Phase == LinkPhase.NoGame) _notifiedRestart = false;
            if (_notifiedRestart || state.Phase != LinkPhase.Failed || state.Reason != FailureReason.OtherBuildDll) return;
            _notifiedRestart = true;
            ShowBalloon(UiText.Get("Restart StarCraft"),
                UiText.Get("This StarCraft holds another version of the Malco game module. Malco connects once StarCraft restarts."));
        }

        private void ShowBalloon(string title, string text)
        {
            if (!_iconAdded) return;
            var data = IconData(Win32.NifInfo);
            data.InfoTitle = title.Length > 63 ? title.Substring(0, 63) : title;
            data.Info = text.Length > 255 ? text.Substring(0, 255) : text;
            data.InfoFlags = Win32.NiifInfo;
            Win32.ShellNotifyIcon(Win32.NimModify, ref data);
        }

        // The loop ends on the flag rather than on WM_QUIT, which a menu's modal loop can take.
        private void Quit()
        {
            _quitting = true;
            if (_menuOpen) Win32.EndMenu();
            RemoveIcon();
            Win32.PostMessage(_window, Win32.WmNull, IntPtr.Zero, IntPtr.Zero);
        }

        private void LoadIcon()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "assets", "overlay-mutalisk.ico");
            _icon = Win32.LoadImage(IntPtr.Zero, path, Win32.ImageIcon, 0, 0, Win32.LoadFromFile | Win32.LoadDefaultSize);
            _ownsIcon = _icon != IntPtr.Zero;
            if (_icon == IntPtr.Zero) _icon = Win32.LoadIcon(IntPtr.Zero, new IntPtr(32512));
        }

        private void AddIcon()
        {
            var data = IconData(Win32.NifMessage | Win32.NifIcon | Win32.NifTip);
            _iconAdded = Win32.ShellNotifyIcon(Win32.NimAdd, ref data);
            if (!_iconAdded)
            {
                AppLog.Warn("tray icon could not be added");
                return;
            }

            data.Version = Win32.NotifyIconVersion4;
            Win32.ShellNotifyIcon(Win32.NimSetVersion, ref data);
        }

        private void UpdateTip()
        {
            if (_quitting) return;
            if (!_iconAdded)
            {
                AddIcon();
                return;
            }

            var data = IconData(Win32.NifTip);
            Win32.ShellNotifyIcon(Win32.NimModify, ref data);
        }

        private void RemoveIcon()
        {
            if (!_iconAdded) return;
            var data = IconData(0);
            Win32.ShellNotifyIcon(Win32.NimDelete, ref data);
            _iconAdded = false;
        }

        private Win32.NotifyIconData IconData(uint flags)
        {
            var tip = "Malco " + _version + " - " + StatusText.Title(Volatile.Read(ref _state));
            if (Volatile.Read(ref _update).Kind == UpdateKind.Required) tip += "\n" + UiText.Get("A required update is available. It installs after the match");
            return new Win32.NotifyIconData
            {
                Size = (uint)Marshal.SizeOf<Win32.NotifyIconData>(),
                Window = _window,
                Id = 1,
                Flags = flags,
                CallbackMessage = TrayMessage,
                Icon = _icon,
                Tip = tip.Length > 127 ? tip.Substring(0, 127) : tip,
            };
        }
    }
}
