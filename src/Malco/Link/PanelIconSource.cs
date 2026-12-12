using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using BwrApi.Client;
using BwrApi.Native;
using Malco.Diagnostics;
using Malco.Panel;
using Malco.Shell;

namespace Malco.Link
{
    internal sealed class PanelIconSource
    {
        private const int Side = 48;

        private uint _triedPid;

        public void BuildOnce(uint pid)
        {
            if (PanelIcons.Ready || _triedPid == pid) return;
            _triedPid = pid;
            Task.Run(() =>
            {
                try
                {
                    Build(pid);
                }
                catch (Exception error)
                {
                    AppLog.Error("settings icons could not be read", error);
                }
            });
        }

        private static void Build(uint pid)
        {
            var game = Win32.ProcessImagePath(pid);
            if (!ReadIconTables(game, out var upgradeIcons, out var techIcons, out var weaponIcons))
            {
                AppLog.Warn("settings icons could not be read: the game data has no icon tables");
                return;
            }

            var wanted = new List<(string Key, uint Icon)>();
            foreach (var key in PanelIcons.Keys)
            {
                var icon = IconOf(key, upgradeIcons, techIcons, weaponIcons);
                if (icon >= 0) wanted.Add((key, (uint)icon));
            }

            var ids = wanted.Select(entry => entry.Icon).Distinct().ToArray();
            var started = Stopwatch.GetTimestamp();
            var pictures = BwrSession.PictureRead(game, BwrGameImage.CommandIcon, ids, Side).ToDictionary(picture => picture.Id);
            var icons = new List<KeyValuePair<string, byte[]>>(wanted.Count);
            foreach (var entry in wanted)
            {
                if (pictures.TryGetValue(entry.Icon, out var picture) && picture.Status == BwrStatus.Ok)
                {
                    icons.Add(new KeyValuePair<string, byte[]>(entry.Key, Center(picture)));
                }
            }

            PanelIcons.Save(PanelIcons.Pack(Side, Side, icons));
            AppLog.Info("settings icons saved: " + icons.Count + " of " + wanted.Count + " in " + Stopwatch.GetElapsedTime(started).TotalMilliseconds.ToString("0") + " ms");
        }

        private static bool ReadIconTables(string game, out ushort[] upgradeIcons, out ushort[] techIcons, out ushort[] weaponIcons)
        {
            upgradeIcons = null;
            techIcons = null;
            weaponIcons = null;
            using var lease = BwrSession.DatRead(game, BwrSource.DatUpgrades | BwrSource.DatTech | BwrSource.DatWeapons);
            if (lease.Frame.DatUpgrades is not BwrDatUpgrades upgrades || lease.Frame.DatTech is not BwrDatTech tech || lease.Frame.DatWeapons is not BwrDatWeapons weapons) return false;
            upgradeIcons = upgrades.Icon.ToArray();
            techIcons = tech.Icon.ToArray();
            weaponIcons = weapons.Icon.ToArray();
            return true;
        }

        private static int IconOf(string key, ushort[] upgradeIcons, ushort[] techIcons, ushort[] weaponIcons)
        {
            var colon = key.IndexOf(':');
            if (colon < 0 || !int.TryParse(key.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var id)) return -1;
            switch (key.Substring(0, colon))
            {
                case "upgrade":
                    return id < upgradeIcons.Length ? upgradeIcons[id] : -1;
                case "tech":
                    return id < techIcons.Length ? techIcons[id] : -1;
                case "weapon":
                    return id < weaponIcons.Length ? weaponIcons[id] : -1;
                default:
                    return id;
            }
        }

        private static byte[] Center(in BwrGamePicture picture)
        {
            var tile = new byte[Side * Side * 4];
            var width = (int)Math.Min(picture.Width, Side);
            var height = (int)Math.Min(picture.Height, Side);
            var left = (Side - width) / 2;
            var top = (Side - height) / 2;
            for (var row = 0; row < height; row++)
            {
                Buffer.BlockCopy(picture.Rgba, row * (int)picture.Width * 4, tile, ((top + row) * Side + left) * 4, width * 4);
            }

            return tile;
        }
    }
}
