using System;
using System.IO;
using System.Text;
using System.Text.Json;
using Malco.Configuration.Models;

namespace Malco.Configuration
{
    internal sealed partial class HudLayoutFileStore
    {
        internal const int CurrentSchemaVersion = 3;

        private readonly string _path;

        public HudLayoutFileStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A layout path is required.", nameof(path));
            }

            _path = path;
        }

        public LayoutLoadResult Load()
        {
            if (!File.Exists(_path))
            {
                return new LayoutLoadResult(
                    LayoutLoadStatus.Missing,
                    HudLayoutConfig.CreateDefault(),
                    "No settings file exists; defaults are active.");
            }

            if (!TryRead(_path, out var layout))
            {
                return new LayoutLoadResult(
                    LayoutLoadStatus.ResetToDefaults,
                    HudLayoutConfig.CreateDefault(),
                    "The settings file could not be used and was moved to " + MoveAside() + "; defaults are active.");
            }

            return new LayoutLoadResult(LayoutLoadStatus.Loaded, layout, "Settings loaded.");
        }

        private string MoveAside()
        {
            var aside = _path + ".broken";
            try
            {
                File.Move(_path, aside, true);
                return aside;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "nowhere (" + ex.Message + ")";
            }
        }

        public LayoutSaveResult Save(HudLayoutSnapshot snapshot)
        {
            string attemptPath = null;
            try
            {
                attemptPath = WriteNewTemporary(snapshot);
                File.Move(attemptPath, _path, true);
                attemptPath = null;

                return new LayoutSaveResult(LayoutSaveStatus.Saved, "Settings saved.");
            }
            catch (Exception ex)
            {
                DeleteAttemptFile(attemptPath);
                return new LayoutSaveResult(
                    LayoutSaveStatus.Failed,
                    "Settings could not be saved. The previous source was left unchanged: " +
                    ex.Message);
            }
        }

        private static void DeleteAttemptFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }

        private string WriteNewTemporary(HudLayoutSnapshot snapshot)
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var document = snapshot.ToMutable();
            document.SchemaVersion = CurrentSchemaVersion;
            var json = JsonSerializer.Serialize(document, HudLayoutJson.Default.HudLayoutConfig);
            var attemptPath = _path + ".saving." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(
                    attemptPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    4096,
                    FileOptions.WriteThrough))
                {
                    var bytes = new UTF8Encoding(false).GetBytes(json);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
            }
            catch
            {
                DeleteAttemptFile(attemptPath);
                throw;
            }
            return attemptPath;
        }
    }
}
