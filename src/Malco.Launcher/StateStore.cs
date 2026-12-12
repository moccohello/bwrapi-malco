using System.Text.Json;
using System.Text.RegularExpressions;

namespace Malco.Launcher;

internal static partial class StateStore
{
    public static InstallState Load(InstallRoot root)
    {
        Directory.CreateDirectory(root.StateDirectory);
        Directory.CreateDirectory(root.Versions);
        var state = Read(root);
        if (state == null) state = LegacyMigration.Run(root) ?? new InstallState();
        else LegacyMigration.RemoveLeftovers(root);
        if (state.Current != null && !IsLaunchable(root, state.Current))
        {
            Log.Write("current release is missing: " + state.Current.Path);
            state.Current = state.Previous != null && IsLaunchable(root, state.Previous) ? state.Previous : null;
            state.Previous = null;
        }
        if (state.Previous != null && !IsLaunchable(root, state.Previous)) state.Previous = null;
        if (state.Previous == null) state.StartPending = false;
        AdoptNewestInstalled(root, state);
        Save(root, state);
        return state;
    }

    public static void Save(InstallRoot root, InstallState state)
    {
        var temporary = root.StatePath + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(JsonSerializer.SerializeToUtf8Bytes(state, LauncherJson.Default.InstallState));
                stream.Flush(true);
            }
            File.Move(temporary, root.StatePath, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Write("install state not saved: " + exception.Message);
        }
    }

    public static void WriteMarker(string releaseDirectory, string version, long sequence) =>
        File.WriteAllBytes(
            Path.Combine(releaseDirectory, InstallRoot.MarkerName),
            JsonSerializer.SerializeToUtf8Bytes(
                new ReleaseMarker { Version = version, Sequence = sequence },
                LauncherJson.Default.ReleaseMarker));

    public static List<InstalledRelease> ScanInstalled(InstallRoot root)
    {
        var releases = new List<InstalledRelease>();
        foreach (var directory in Directory.EnumerateDirectories(root.Versions))
        {
            if (directory.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var candidate in new[] { directory, Path.Combine(directory, "payload") })
            {
                var marker = TryReadMarker(candidate);
                if (marker == null || !File.Exists(Path.Combine(candidate, "Malco.exe"))) continue;
                releases.Add(new InstalledRelease
                {
                    Version = marker.Version,
                    Sequence = marker.Sequence,
                    Path = root.RelativePath(candidate)
                });
                break;
            }
        }
        return releases;
    }

    public static void Cleanup(InstallRoot root, InstallState state)
    {
        if (state.Current == null) return;
        var keep = new[] { state.Current, state.Previous }
            .OfType<InstalledRelease>()
            .Select(release => VersionEntry(root, release))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Directory.EnumerateFileSystemEntries(root.Versions))
        {
            if (keep.Contains(entry)) continue;
            try
            {
                if (Directory.Exists(entry)) RemoveRelease(entry);
                else File.Delete(entry);
                Log.Write("removed " + root.RelativePath(entry));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Log.Write("could not remove " + root.RelativePath(entry) + ": " + exception.Message);
            }
        }
        if (!IsLegacyLayout(state.Current) && (state.Previous == null || !IsLegacyLayout(state.Previous)))
        {
            LegacyMigration.TryDelete(() => File.Delete(root.LegacyMarker));
        }
    }

    public static bool IsLegacyLayout(InstalledRelease release)
    {
        var parts = release.Path.Split('/');
        return parts.Length == 3 && parts[0] == "versions" && parts[2] == "payload" &&
               LegacyVersionDirectory().IsMatch(parts[1]);
    }

    public static bool IsLaunchable(InstallRoot root, InstalledRelease release) =>
        File.Exists(Path.Combine(root.FullPath(release), "Malco.exe"));

    private static string VersionEntry(InstallRoot root, InstalledRelease release) =>
        Path.Combine(root.Versions,
            Path.GetRelativePath(root.Versions, root.FullPath(release)).Split(Path.DirectorySeparatorChar)[0]);

    // The marker goes first: a folder that cannot be deleted whole (a file held open) is then no longer a release.
    private static void RemoveRelease(string directory)
    {
        foreach (var marker in Directory.EnumerateFiles(directory, InstallRoot.MarkerName, SearchOption.AllDirectories))
        {
            File.Delete(marker);
        }
        Directory.Delete(directory, true);
    }

    private static InstallState? Read(InstallRoot root)
    {
        try
        {
            return File.Exists(root.StatePath)
                ? JsonSerializer.Deserialize(File.ReadAllBytes(root.StatePath), LauncherJson.Default.InstallState)
                : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Write("install state unreadable, rebuilding from versions: " + exception.Message);
            return null;
        }
    }

    private static void AdoptNewestInstalled(InstallRoot root, InstallState state)
    {
        var installed = ScanInstalled(root).OrderByDescending(release => release.Sequence).ToList();
        var newest = installed.FirstOrDefault();
        if (newest == null || newest.Sequence <= (state.Current?.Sequence ?? 0)) return;
        Log.Write("adopting installed release " + newest.Version + " (" + newest.Sequence + ")");
        if (state.FailedSequence == newest.Sequence) UpdatePolicy.RetryFailed(state);
        state.Previous = state.Current ?? installed.Skip(1).FirstOrDefault();
        state.Current = newest;
        state.StartPending = state.Previous != null;
    }

    private static ReleaseMarker? TryReadMarker(string directory)
    {
        try
        {
            var path = Path.Combine(directory, InstallRoot.MarkerName);
            return File.Exists(path)
                ? JsonSerializer.Deserialize(File.ReadAllBytes(path), LauncherJson.Default.ReleaseMarker)
                : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static class LegacyMigration
    {
        public static InstallState? Run(InstallRoot root)
        {
            var legacyState = LegacyStatePath(root);
            if (!LegacyFiles(root).Any(File.Exists) && !LegacyDirectories(root).Any(Directory.Exists)) return null;

            Log.Write("migrating legacy install layout");
            var sequenceToPath = new Dictionary<long, InstalledRelease>();
            foreach (var directory in Directory.EnumerateDirectories(root.Versions))
            {
                var match = LegacyVersionDirectory().Match(Path.GetFileName(directory));
                var payload = Path.Combine(directory, "payload");
                if (!match.Success || !File.Exists(Path.Combine(payload, "Malco.exe"))) continue;
                var sequence = long.Parse(match.Groups[1].Value);
                var version = ReadLegacyVersion(Path.Combine(directory, "release-envelope.json")) ?? sequence.ToString();
                WriteMarker(payload, version, sequence);
                sequenceToPath[sequence] = new InstalledRelease
                {
                    Version = version,
                    Sequence = sequence,
                    Path = root.RelativePath(payload)
                };
            }

            InstallState? state = null;
            try
            {
                if (File.Exists(legacyState)) state = Convert(File.ReadAllBytes(legacyState), sequenceToPath);
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                Log.Write("legacy state unreadable: " + exception.Message);
            }
            state ??= new InstallState();
            Save(root, state);
            RemoveLeftovers(root);
            return state;
        }

        public static void RemoveLeftovers(InstallRoot root)
        {
            foreach (var file in LegacyFiles(root))
            {
                if (File.Exists(file)) TryDelete(() => File.Delete(file));
            }
            foreach (var directory in LegacyDirectories(root))
            {
                if (Directory.Exists(directory)) TryDelete(() => Directory.Delete(directory, true));
            }
        }

        public static void TryDelete(Action delete)
        {
            try
            {
                delete();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Log.Write("could not remove legacy file: " + exception.Message);
            }
        }

        private static string LegacyStatePath(InstallRoot root) => Path.Combine(root.StateDirectory, "install-state.json");

        private static string[] LegacyFiles(InstallRoot root) =>
        [
            LegacyStatePath(root),
            Path.Combine(root.StateDirectory, "staged-update.json"),
            Path.Combine(root.Root, "launcher-policy.json"),
            Path.Combine(root.Root, "launcher-policy.json.update"),
            Path.Combine(root.Root, "launcher-policy.json.previous"),
            root.Launcher + ".update",
            root.Launcher + ".previous"
        ];

        private static string[] LegacyDirectories(InstallRoot root) =>
        [
            Path.Combine(root.StateDirectory, "startup"),
            Path.Combine(root.Root, "staging")
        ];

        private static InstallState? Convert(byte[] bytes, Dictionary<long, InstalledRelease> releases)
        {
            using var document = JsonDocument.Parse(bytes);
            var legacy = document.RootElement;
            if (legacy.ValueKind != JsonValueKind.Object) return null;

            static long? Sequence(JsonElement parent, string name) =>
                parent.ValueKind == JsonValueKind.Object &&
                parent.TryGetProperty(name, out var value) &&
                value.ValueKind == JsonValueKind.Object &&
                value.TryGetProperty("sequence", out var sequence) &&
                sequence.ValueKind == JsonValueKind.Number &&
                sequence.TryGetInt64(out var number)
                    ? number
                    : null;

            InstalledRelease? Reference(JsonElement parent, string name) =>
                Sequence(parent, name) is { } sequence && releases.TryGetValue(sequence, out var release) ? release : null;

            var state = new InstallState
            {
                Current = Reference(legacy, "current"),
                Previous = Reference(legacy, "last_known_good"),
                FeedSequence = legacy.TryGetProperty("highest_accepted_sequence", out var highest) &&
                               highest.ValueKind == JsonValueKind.Number && highest.TryGetInt64(out var accepted)
                    ? accepted
                    : 0
            };
            state.StartPending = state.Previous != null &&
                legacy.TryGetProperty("pending", out var pending) &&
                pending.ValueKind == JsonValueKind.Object;
            if (legacy.TryGetProperty("last_rollback", out var rollback) &&
                rollback.ValueKind == JsonValueKind.Object &&
                Sequence(rollback, "from") is { } failed)
            {
                state.FailedSequence = failed;
                state.FailedAttempts = UpdatePolicy.StartAttempts;
                if (rollback.TryGetProperty("update_requirement", out var requirement) &&
                    requirement.ValueKind == JsonValueKind.String &&
                    requirement.GetString() == "required")
                {
                    state.RequiredSequence = failed;
                }
            }
            return state;
        }

        private static string? ReadLegacyVersion(string envelopePath)
        {
            try
            {
                using var envelope = JsonDocument.Parse(File.ReadAllBytes(envelopePath));
                var signed = System.Convert.FromBase64String(envelope.RootElement.GetProperty("signed").GetString() ?? "");
                using var manifest = JsonDocument.Parse(signed);
                return manifest.RootElement.GetProperty("version").GetString();
            }
            catch (Exception exception) when (exception is JsonException or IOException or KeyNotFoundException
                                                  or InvalidOperationException or FormatException
                                                  or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    [GeneratedRegex("^([0-9]{20})-[0-9a-f]{64}$")]
    private static partial Regex LegacyVersionDirectory();
}
