using System;
using System.Threading;
using System.Windows;
using Malco.Bootstrap;
using Malco.Configuration.Models;
using Malco.Localization;
using Malco.Shell.Control;
using Malco.Updates;

namespace Malco
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = @"Local\Malco.Desktop.SingleInstance.v1";
        private const string FromLauncherArgument = "--from-launcher";

        [STAThread]
        private static int Main(string[] args)
        {
            InstalledLaunchAuthorization installedLayout = null;
            var installed = InstalledLaunchAuthorization.IsInstalledVersionLayout();
            var fromLauncher = args.Length == 1 && string.Equals(args[0], FromLauncherArgument, StringComparison.Ordinal);
            StartupHandshakeReporter startupHandshake = null;
            if (args.Length == 1 && string.Equals(args[0], "--quit", StringComparison.Ordinal))
            {
                return (int)MalcoControlProtocol.RequestQuit(SingleInstanceMutexName);
            }
            if (installed && !fromLauncher)
            {
                if ((args.Length != 2 && args.Length != 4) ||
                    !string.Equals(args[0], "--launch-token", StringComparison.Ordinal))
                {
                    return (int)MalcoControlExitCode.Usage;
                }
                if (args.Length == 4 &&
                    (!string.Equals(args[2], "--startup-token", StringComparison.Ordinal) ||
                     !StartupHandshakeReporter.TryCreate(args[3], out startupHandshake)))
                {
                    return (int)MalcoControlExitCode.Usage;
                }
                if (!InstalledLaunchAuthorization.TryConsume(args[1], out installedLayout))
                {
                    return (int)MalcoControlExitCode.Usage;
                }
            }
            else if (!installed && args.Length != 0)
            {
                return (int)MalcoControlExitCode.Usage;
            }

            string handoffRoot = null;
            bool releaseCreated = true;
            using (var releaseMutex = installedLayout != null
                ? new Mutex(true, installedLayout.ReleaseMutexName, out releaseCreated)
                : null)
            {
                if (!releaseCreated) return (int)MalcoControlExitCode.Refused;
                bool createdNew;
                using (var mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
                {
                    if (!createdNew)
                    {
                        // A mutex collision alone does not prove that a healthy Malco
                        // primary or control server owns it. Do not report a verified
                        // successful launch when no primary handshake occurred.
                        return fromLauncher ? (int)MalcoControlExitCode.Success : (int)MalcoControlExitCode.Refused;
                    }

                    if (installedLayout != null)
                    {
                        var root = AppPaths.InstallDirectory;
                        var next = LauncherHandoff.FindNextLauncher(root);
                        if (next != null)
                        {
                            startupHandshake?.ReportNow();
                            startupHandshake = null;
                            if (LauncherHandoff.TryReplaceLauncher(
                                    root,
                                    next,
                                    installedLayout.LauncherProcessId,
                                    installedLayout.LauncherStartTimeUtcTicks))
                            {
                                handoffRoot = root;
                            }
                        }
                    }

                    if (handoffRoot == null)
                    {
                        var app = new System.Windows.Application
                        {
                            ShutdownMode = ShutdownMode.OnExplicitShutdown
                        };
                        using (var bootstrapper = new OverlayBootstrapper(installedLayout, installed))
                        {
                            var window = bootstrapper.CreateWindow();
                            if (startupHandshake != null)
                            {
                                startupHandshake.Attach(window);
                            }
                            app.MainWindow = window;
                            app.Run(window);
                        }
                    }
                }
            }
            if (handoffRoot != null) LauncherHandoff.StartLauncher(handoffRoot);
            return (int)MalcoControlExitCode.Success;
        }

    }

}