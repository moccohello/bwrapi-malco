using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Malco.Diagnostics
{
    internal static class AppLog
    {
        private const long FileLimit = 1024 * 1024;
        private const int Backups = 2;
        private static readonly object Gate = new object();
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private static string _path;


        public static void Initialize(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                lock (Gate) _path = System.IO.Path.Combine(directory, "malco.log");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                lock (Gate) _path = null;
            }
        }

        public static void Info(string message) => Write("INFO", message);

        public static void Warn(string message) => Write("WARN", message);

        public static void Error(string message, Exception error = null) =>
            Write("ERROR", error == null ? message : message + Environment.NewLine + error);

        private static void Write(string level, string message)
        {
            lock (Gate)
            {
                if (_path == null) return;
                try
                {
                    Rotate();
                    var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) +
                               " " + level + " " + message + Environment.NewLine;
                    File.AppendAllText(_path, line, Utf8);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                }
            }
        }

        private static void Rotate()
        {
            var current = new FileInfo(_path);
            if (!current.Exists || current.Length < FileLimit) return;
            for (var index = Backups; index >= 1; index--)
            {
                var source = index == 1 ? _path : Backup(index - 1);
                var target = Backup(index);
                if (!File.Exists(source)) continue;
                File.Copy(source, target, true);
            }

            File.WriteAllText(_path, string.Empty);
        }

        private static string Backup(int index) =>
            System.IO.Path.ChangeExtension(_path, index.ToString(CultureInfo.InvariantCulture) + ".log");
    }
}
