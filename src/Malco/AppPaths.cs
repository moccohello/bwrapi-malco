using System;
using System.IO;

namespace Malco
{
    internal static class AppPaths
    {
        private const string VersionsDirectoryName = "versions";
        private const string LauncherFileName = "Malco.Launcher.exe";
        private const string DataDirectoryName = "data";

        private static readonly string ExecutableDirectory = Path.GetFullPath(AppContext.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        private static readonly string InstallRoot = FindInstallRoot();

        public static bool IsInstalled => InstallRoot != null;

        public static string InstallDirectory => InstallRoot ?? ExecutableDirectory;

        public static string LauncherPath => InstallRoot == null ? null : Path.Combine(InstallRoot, LauncherFileName);

        public static string UserDataDirectory => Path.Combine(InstallDirectory, DataDirectoryName);

        public static string UserLayoutPath => Path.Combine(UserDataDirectory, "hud-layout.json");

        private static string FindInstallRoot()
        {
            var versions = Directory.GetParent(ExecutableDirectory);
            var root = versions?.Parent;
            if (root == null || !string.Equals(versions.Name, VersionsDirectoryName, StringComparison.OrdinalIgnoreCase)) return null;
            return File.Exists(Path.Combine(root.FullName, LauncherFileName)) ? root.FullName : null;
        }
    }
}
