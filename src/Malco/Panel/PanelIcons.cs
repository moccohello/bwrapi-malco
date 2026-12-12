using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Malco.Diagnostics;
using Malco.Models;

namespace Malco.Panel
{
    internal static class PanelIcons
    {
        public static string CachePath => Path.Combine(AppPaths.UserDataDirectory, "icons.bin");

        public static readonly IReadOnlyList<string> Keys = WantedKeys();

        private static readonly string Version = typeof(PanelIcons).Assembly.GetName().Version + "/" +
                                                 Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(" ", Keys))), 0, 8);

        private static readonly object Sync = new object();
        private static byte[] _atlas;
        private static bool _read;

        public static bool Ready => Load() != null;

        public static byte[] Load()
        {
            lock (Sync)
            {
                if (!_read)
                {
                    _atlas = ReadCache();
                    _read = true;
                }

                return _atlas;
            }
        }

        public static void Save(byte[] atlas)
        {
            Directory.CreateDirectory(AppPaths.UserDataDirectory);
            var temporary = CachePath + ".tmp";
            File.WriteAllBytes(temporary, atlas);
            File.Move(temporary, CachePath, true);
            lock (Sync)
            {
                _atlas = atlas;
                _read = true;
            }
        }

        private static byte[] ReadCache()
        {
            try
            {
                var atlas = File.ReadAllBytes(CachePath);
                if (atlas.Length < 4) return null;
                var length = BitConverter.ToInt32(atlas, 0);
                if (length <= 0 || length > atlas.Length - 4) return null;
                using var head = JsonDocument.Parse(atlas.AsMemory(4, length));
                return head.RootElement.ValueKind == JsonValueKind.Object &&
                       head.RootElement.TryGetProperty("version", out var version) &&
                       version.ValueKind == JsonValueKind.String && version.GetString() == Version ? atlas : null;
            }
            catch (Exception error) when (error is FileNotFoundException || error is DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
            {
                AppLog.Warn("icon cache could not be read: " + error.Message);
                return null;
            }
        }

        private static string[] WantedKeys()
        {
            var keys = new List<string>();
            foreach (var race in new[] { Race.Terran, Race.Zerg, Race.Protoss })
            {
                foreach (var branch in TechTreeCatalog.GetRaceCatalog(race).Branches)
                {
                    foreach (var item in branch.Items.Prepend(branch.Building)) keys.Add(item.Key);
                }

                foreach (var unit in AbilityCatalog.ForRace(race))
                {
                    keys.Add(TechTreeItem.UnitKey(unit.UnitId));
                    foreach (var ability in unit.Abilities) keys.Add(PanelCatalog.AbilityIconKey(ability));
                }
            }

            foreach (var spell in PanelCatalog.SpellTimerKinds) keys.Add(PanelCatalog.SpellKey(spell.Kind));
            foreach (var unitId in PanelCatalog.BurrowingUnitIds) keys.Add(TechTreeItem.UnitKey(unitId));
            return keys.Distinct(StringComparer.Ordinal).ToArray();
        }

        public static byte[] Pack(int width, int height, IReadOnlyList<KeyValuePair<string, byte[]>> icons)
        {
            var size = width * height * 4;
            var header = new MemoryStream();
            using (var w = new Utf8JsonWriter(header))
            {
                w.WriteStartObject();
                w.WriteString("version", Version);
                w.WriteNumber("w", width);
                w.WriteNumber("h", height);
                w.WriteStartArray("keys");
                foreach (var icon in icons) w.WriteStringValue(icon.Key);
                w.WriteEndArray();
                w.WriteEndObject();
            }

            var json = header.ToArray();
            var result = new byte[4 + json.Length + icons.Count * size];
            BitConverter.TryWriteBytes(result.AsSpan(0, 4), json.Length);
            json.CopyTo(result, 4);
            for (var index = 0; index < icons.Count; index++)
            {
                if (icons[index].Value.Length != size) throw new ArgumentException("icon " + icons[index].Key + " is not " + width + "x" + height + " RGBA");
                icons[index].Value.CopyTo(result, 4 + json.Length + index * size);
            }

            return result;
        }
    }
}
