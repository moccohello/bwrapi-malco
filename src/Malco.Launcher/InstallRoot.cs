namespace Malco.Launcher;

internal sealed class InstallRoot(string root)
{
    public const string MarkerName = "malco-release.json";
    public const string LauncherName = "Malco.Launcher.exe";

    public string Root { get; } = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
    public string Versions => Path.Combine(Root, "versions");
    public string StateDirectory => Path.Combine(Root, "state");
    public string StatePath => Path.Combine(StateDirectory, "install.json");
    public string Logs => Path.Combine(Root, "logs");
    public string Data => Path.Combine(Root, "data");
    public string Launcher => Path.Combine(Root, LauncherName);
    public string OldLauncher => Launcher + ".old";
    public string NewLauncher => Launcher + ".new";
    public string LegacyMarker => Path.Combine(Root, ".malco-install-root");

    public string FullPath(InstalledRelease release) =>
        Path.GetFullPath(Path.Combine(Root, release.Path.Replace('/', Path.DirectorySeparatorChar)));

    public string RelativePath(string fullPath) =>
        Path.GetRelativePath(Root, fullPath).Replace(Path.DirectorySeparatorChar, '/');
}
