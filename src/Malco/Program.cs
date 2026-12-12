using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Malco.Configuration;
using Malco.Diagnostics;
using Malco.Integration.Telemetry;
using Malco.Link;
using Malco.Localization;
using Malco.Panel;
using Malco.Settings;
using Malco.Settings.Controller;
using Malco.Shell;
using Malco.Telemetry;
using Malco.Updates;

namespace Malco
{
    internal static class Program
    {
        private const string FromLauncherArgument = "--from-launcher";
        private const string RestartedArgument = "--restarted";

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 1 && string.Equals(args[0], "--quit", StringComparison.Ordinal))
            {
                return (int)QuitSignal.Request();
            }

            var viaLauncher = Array.IndexOf(args, FromLauncherArgument) >= 0;
            if (!viaLauncher && AppPaths.LauncherPath != null && LauncherCheck.StartLauncher(AppPaths.LauncherPath, null))
            {
                return 0;
            }

            using var mutex = new Mutex(true, QuitSignal.InstanceMutexName, out var createdNew);
            if (!createdNew) return 0;

            AppLog.Initialize(Path.Combine(AppPaths.InstallDirectory, "logs"));
            var version = CurrentVersion();
            using var telemetry = MalcoTelemetryIntegration.Create(version);
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                AppLog.Error("unhandled exception", e.ExceptionObject as Exception);
                telemetry.Error(TelemetryErrorKind.UnhandledException);
                telemetry.Dispose();
            };
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                AppLog.Error("unobserved task exception", e.Exception);
                telemetry.Error(TelemetryErrorKind.Other);
                e.SetObserved();
            };
            AppLog.Info("Malco " + version + " started");

            var store = new HudLayoutFileStore(AppPaths.UserLayoutPath);
            var loaded = store.Load();
            if (loaded.Status == LayoutLoadStatus.ResetToDefaults) AppLog.Warn(loaded.Message);
            var layout = loaded.Layout;
            UiText.Initialize(layout.Language);
            var settings = new SettingsController(layout);
            var hub = new SettingsHub(settings, store, telemetry, loaded.Status != LayoutLoadStatus.Missing);
            telemetry.AppStarted(UiText.CurrentLanguage, viaLauncher);
            using var shell = new TrayShell(hub, version, AppPaths.LauncherPath);
            var launcher = AppPaths.LauncherPath;
            var app = new PanelApp(
                version,
                () => shell.Update,
                launcher == null ? null : shell.RequestApply);
            var start = layout.StartStarCraft && Array.IndexOf(args, RestartedArgument) < 0 ? GameStart.Once(BattleNet.AskForStarCraft) : GameStart.Never();
            using var link = new GameLink(hub, app, shell.ShowState, telemetry, start, shell.SettingsHotkey);
            hub.PublishTo(link.UpdateSettings);
            using var quit = new QuitSignal(shell.RequestQuit);
            link.Start();
            using var updates = new UpdateAgent(AppPaths.LauncherPath, () => link.State, shell.ShowUpdate, shell.RequestApply);
            if (AppPaths.IsInstalled) updates.Start();
            shell.Run(link);
            AppLog.Info("Malco stopped");
            return 0;
        }

        private static string CurrentVersion()
        {
            var version = typeof(Program).Assembly.GetName().Version;
            if (version == null) return string.Empty;
            return version.Revision == 0 ? version.ToString(3) : version.ToString();
        }
    }
}
