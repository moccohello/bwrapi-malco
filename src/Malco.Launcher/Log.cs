using System.Text;

namespace Malco.Launcher;

internal static class Log
{
    private const long RotateBytes = 1024 * 1024;
    private static readonly Lock Gate = new();
    private static string? _path;

    public static void Open(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            _path = Path.Combine(directory, "launcher.log");
            var info = new FileInfo(_path);
            if (info.Exists && info.Length > RotateBytes)
            {
                File.Move(_path, Path.Combine(directory, "launcher.1.log"), true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _path = null;
        }
    }

    public static void Write(string message)
    {
        if (_path == null) return;
        lock (Gate)
        {
            try
            {
                File.AppendAllText(
                    _path,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + Environment.ProcessId + "] " + message + "\r\n",
                    Encoding.UTF8);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
