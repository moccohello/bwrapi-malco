using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Malco.Diagnostics;
using Microsoft.Win32;

namespace Malco.Shell
{
    internal static class BattleNet
    {
        private const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\";

        public static bool AskForStarCraft()
        {
            var app = InstallLocation("Battle.net");
            if (app == null || InstallLocation("StarCraft") == null) return false;
            try
            {
                var ask = new ProcessStartInfo(Path.Combine(app, "Battle.net.exe"), "--exec=\"launch S1\"")
                {
                    WorkingDirectory = app,
                    UseShellExecute = false
                };
                Process.Start(ask)?.Dispose();
                AppLog.Info("asked Battle.net for StarCraft");
                return true;
            }
            catch (Exception error) when (error is Win32Exception || error is InvalidOperationException)
            {
                AppLog.Warn("Battle.net did not start: " + error.Message);
                return false;
            }
        }

        private static string InstallLocation(string product)
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var key = machine.OpenSubKey(Uninstall + product);
            return key?.GetValue("InstallLocation") as string;
        }
    }
}
