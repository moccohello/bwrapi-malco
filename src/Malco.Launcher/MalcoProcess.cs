using System.Diagnostics;

namespace Malco.Launcher;

internal interface IMalcoRunner
{
    int? Start(string releaseDirectory, TimeSpan watch);
}

internal sealed class MalcoProcess(string uiLanguage, bool restarted) : IMalcoRunner
{
    public const string SingleInstanceMutex = @"Local\Malco.Desktop.SingleInstance.v1";

    public int? Start(string releaseDirectory, TimeSpan watch)
    {
        var start = StartInfo(releaseDirectory);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Malco.exe did not start");
        Log.Write("started " + start.FileName + " pid " + process.Id);
        if (watch <= TimeSpan.Zero || !process.WaitForExit(watch)) return null;
        Log.Write("Malco.exe exited with code " + process.ExitCode + " within " + watch.TotalSeconds + "s");
        return process.ExitCode;
    }

    // Malco asks Battle.net for the game when the user starts it, and not when an update restarts it.
    public ProcessStartInfo StartInfo(string releaseDirectory)
    {
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(releaseDirectory, "Malco.exe"),
            WorkingDirectory = releaseDirectory,
            UseShellExecute = false
        };
        start.ArgumentList.Add("--from-launcher");
        if (restarted) start.ArgumentList.Add("--restarted");
        start.Environment["MALCO_UI_LANGUAGE"] = uiLanguage;
        return start;
    }

    public static bool IsRunning()
    {
        try
        {
            if (!Mutex.TryOpenExisting(SingleInstanceMutex, out var mutex)) return false;
            mutex.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    public static bool WaitForExit(TimeSpan timeout)
    {
        var stopwatch = Stopwatch.StartNew();
        while (IsRunning())
        {
            if (stopwatch.Elapsed > timeout) return false;
            Thread.Sleep(200);
        }
        return true;
    }
}

internal static class SelfUpdate
{
    public static void Apply(InstallRoot root, string releaseDirectory)
    {
        var candidate = Path.Combine(releaseDirectory, "launcher", InstallRoot.LauncherName);
        try
        {
            if (!File.Exists(candidate) || File.Exists(root.Launcher) && SameContent(candidate, root.Launcher)) return;
            using (var input = File.OpenRead(candidate))
            using (var output = new FileStream(root.NewLauncher, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(true);
            }
            if (File.Exists(root.Launcher)) File.Replace(root.NewLauncher, root.Launcher, root.OldLauncher);
            else File.Move(root.NewLauncher, root.Launcher);
            Log.Write("launcher replaced from " + root.RelativePath(candidate));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Write("launcher replacement failed: " + exception.Message);
            if (!File.Exists(root.Launcher) && File.Exists(root.OldLauncher)) File.Move(root.OldLauncher, root.Launcher);
            TryDelete(root.NewLauncher);
        }
    }

    public static void RemoveLeftovers(InstallRoot root)
    {
        TryDelete(root.OldLauncher);
        TryDelete(root.NewLauncher);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static bool SameContent(string left, string right)
    {
        if (new FileInfo(left).Length != new FileInfo(right).Length) return false;
        using var a = File.OpenRead(left);
        using var b = File.OpenRead(right);
        return System.Security.Cryptography.SHA256.HashData(a).AsSpan()
            .SequenceEqual(System.Security.Cryptography.SHA256.HashData(b));
    }
}
