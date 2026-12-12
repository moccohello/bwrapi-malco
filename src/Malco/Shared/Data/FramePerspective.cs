using System;
using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal sealed class StormArea
    {
        public ulong Id { get; set; }

        public int MapX { get; set; }

        public int MapY { get; set; }

        public int RemainingFrames { get; set; }
    }

    internal sealed class FramePerspective
    {
        private const ushort PsionicStormBulletTypeId = 157;

        private readonly ReusePool<StormArea> _stormPool = new ReusePool<StormArea>();
        private readonly ReusePool<UpgradeState> _researchPool = new ReusePool<UpgradeState>();
        private readonly HashSet<ulong> _selection = new HashSet<ulong>();
        private readonly HashSet<int> _participants = new HashSet<int>();
        private readonly HashSet<int> _selectedOwners = new HashSet<int>();
        private readonly HashSet<int> _unknownLarvaOwners = new HashSet<int>();
        private readonly Dictionary<(int Owner, ulong Hatchery), int> _larvaByHatchery =
            new Dictionary<(int, ulong), int>();

        private int? _replayPerspectivePlayerId;

        public int PlayerId { get; private set; } = -1;

        public Race Race { get; private set; }

        public bool HasReliableUpgradeState { get; private set; }

        public int? NuclearMissiles { get; private set; }

        public List<StormArea> Storms { get; } = new List<StormArea>();

        public List<UpgradeState> Researches { get; } = new List<UpgradeState>();

        public Dictionary<int, int?> UpgradeMaxLevels { get; } = new Dictionary<int, int?>();

        public Dictionary<int, bool?> TechAvailability { get; } = new Dictionary<int, bool?>();

        public void ResetSessionState()
        {
            _replayPerspectivePlayerId = null;
        }

        public void Read(FrameSnapshot source)
        {
            ReadOnlySpan<FramePlayer> players = source.Players;
            ReadOnlySpan<FrameUnit> units = source.Units;
            bool hasSelection = source.SelectionIds != null;
            _selection.Clear();
            if (hasSelection)
            {
                foreach (ulong id in source.SelectionIds) _selection.Add(id);
            }

            bool watching = source.IsWatching;
            int perspective = ResolvePlayerId(source, players, units, hasSelection, watching);
            ushort sight = watching ? source.ViewedPlayers : SharedSight(players, perspective);
            byte? perspectiveRace = null;
            for (int index = 0; index < players.Length; index++)
            {
                if (players[index].Id != perspective) continue;
                perspectiveRace = players[index].Race;
                break;
            }

            PlayerId = perspective;
            Race = ConvertRace(perspectiveRace);
            HasReliableUpgradeState = source.UpgradeStateReliable;

            var types = source.UnitTypes;
            CountLarvae(units);
            for (int index = 0; index < units.Length; index++)
            {
                FrameUnit unit = units[index];
                int type = unit.UnitType;
                unit.IsBuilding = types.IsBuilding(type);
                unit.IsWorker = types.IsWorker(type);
                unit.IsSubunit = types.IsSubunit(type);
                unit.IsLiftable = types.IsLiftable(type);
                unit.IsResourceDepot = types.IsResourceDepot(type);
                unit.IsOrganic = types.IsOrganic(type);
                unit.Race = types.RaceOf(type);
                unit.Visible = unit.Owner == perspective ||
                    InSight(sight, unit.Owner) ||
                    (IsDetected(unit, sight) && (unit.VisibleTo & sight) != 0);
                unit.ConnectedLarvaCount = unit.IsLarvaProducer ? ConnectedLarvaCount(unit.Id, unit.Owner) : null;
            }

            _stormPool.Reset();
            Storms.Clear();
            ReadOnlySpan<FrameBullet> bullets = source.Bullets;
            for (int index = 0; index < bullets.Length; index++)
            {
                ref readonly FrameBullet bullet = ref bullets[index];
                if (bullet.BulletType != PsionicStormBulletTypeId ||
                    bullet.X == short.MinValue || bullet.Y == short.MinValue ||
                    bullet.RemoveTimer is not byte remaining || remaining == 0 ||
                    (bullet.VisibleTo & sight) == 0)
                {
                    continue;
                }

                StormArea storm = _stormPool.Next();
                storm.Id = bullet.Id;
                storm.MapX = bullet.X;
                storm.MapY = bullet.Y;
                storm.RemainingFrames = remaining;
                Storms.Add(storm);
            }

            NuclearMissiles = null;
            ReadOnlySpan<FrameUnitCount> counts = source.UnitCounts;
            for (int index = 0; index < counts.Length; index++)
            {
                if (counts[index].Player == perspective && counts[index].UnitType == AbilityCatalog.TerranNuclearMissileUnitId &&
                    counts[index].Completed is uint completed && completed <= int.MaxValue)
                {
                    NuclearMissiles = (int)completed;
                }
            }

            _researchPool.Reset();
            Researches.Clear();
            UpgradeMaxLevels.Clear();
            TechAvailability.Clear();
            if (source.UpgradeStateReliable)
            {
                foreach (FrameUpgrade upgrade in source.Upgrades)
                {
                    if (upgrade.Player == perspective) AddUpgrade(upgrade, source);
                }

                foreach (FrameTech tech in source.Techs)
                {
                    if (tech.Player == perspective) AddTech(tech, source.TechResearchTime);
                }
            }
        }

        private static ushort SharedSight(ReadOnlySpan<FramePlayer> players, int player)
        {
            if (player < 0 || player >= 16) return 0;
            int sight = 1 << player;
            for (int index = 0; index < players.Length; index++)
            {
                if (players[index].SharedVision is ushort shared && ((shared >> player) & 1) != 0 &&
                    players[index].Id < 16)
                {
                    sight |= 1 << players[index].Id;
                }
            }

            return (ushort)sight;
        }

        private static bool InSight(ushort sight, int player) =>
            player < 16 && ((sight >> player) & 1) != 0;

        private static bool IsDetected(FrameUnit unit, ushort sight) =>
            unit.RequiresDetection != true || unit.DetectedBy == uint.MaxValue || (unit.DetectedBy & sight) != 0;

        private void CountLarvae(ReadOnlySpan<FrameUnit> units)
        {
            _larvaByHatchery.Clear();
            _unknownLarvaOwners.Clear();
            for (int index = 0; index < units.Length; index++)
            {
                FrameUnit larva = units[index];
                if (larva.UnitType != UnitIds.Larva || larva.HitPoints <= 0 || larva.Hallucination == true) continue;
                if (!larva.Hallucination.HasValue || !larva.HasHatcheryParent.HasValue)
                {
                    _unknownLarvaOwners.Add(larva.Owner);
                    continue;
                }

                if (larva.HasHatcheryParent != true) continue;
                var key = (larva.Owner, larva.Hatchery);
                _larvaByHatchery.TryGetValue(key, out int count);
                _larvaByHatchery[key] = count + 1;
            }
        }

        private int? ConnectedLarvaCount(ulong hatchery, int owner)
        {
            if (_unknownLarvaOwners.Contains(owner)) return null;
            _larvaByHatchery.TryGetValue((owner, hatchery), out int count);
            return count;
        }

        private int ResolvePlayerId(
            FrameSnapshot source,
            ReadOnlySpan<FramePlayer> players,
            ReadOnlySpan<FrameUnit> units,
            bool hasSelection,
            bool watching)
        {
            if (!watching)
            {
                _replayPerspectivePlayerId = null;
                return source.LocalPlayer;
            }

            _participants.Clear();
            foreach (FramePlayer player in players) _participants.Add(player.Id);
            ushort viewed = source.ViewedPlayers;
            if (System.Numerics.BitOperations.PopCount(viewed) == 1)
            {
                int viewer = System.Numerics.BitOperations.TrailingZeroCount(viewed);
                if (_participants.Contains(viewer))
                {
                    _replayPerspectivePlayerId = viewer;
                    return viewer;
                }
            }

            _selectedOwners.Clear();
            if (hasSelection)
            {
                for (int index = 0; index < units.Length; index++)
                {
                    if (_selection.Contains(units[index].Id) && _participants.Contains(units[index].Owner))
                    {
                        _selectedOwners.Add(units[index].Owner);
                    }
                }
            }

            if (_selectedOwners.Count == 1)
            {
                foreach (int owner in _selectedOwners) _replayPerspectivePlayerId = owner;
            }

            if (!_replayPerspectivePlayerId.HasValue ||
                !_participants.Contains(_replayPerspectivePlayerId.Value))
            {
                int? lowest = null;
                foreach (int participant in _participants)
                {
                    if (!lowest.HasValue || participant < lowest.Value) lowest = participant;
                }

                _replayPerspectivePlayerId = lowest;
            }

            return _replayPerspectivePlayerId ?? -1;
        }

        private void AddUpgrade(in FrameUpgrade source, FrameSnapshot frame)
        {
            UpgradeMaxLevels[source.UpgradeType] = source.MaxLevel;
            int maxLevel = source.MaxLevel ?? MaxRepeats(frame, source.UpgradeType);
            int level = source.Level ?? 0;
            int remaining = (int)(source.RemainingFrames ?? 0);
            if (level > 0)
            {
                Researches.Add(Upgrade(source.UpgradeType, maxLevel, level, false, 0, 0));
            }

            if (source.InProgress == true && source.RemainingFrames.HasValue)
            {
                int nextLevel = level + 1;
                Researches.Add(Upgrade(source.UpgradeType, maxLevel, nextLevel, true, remaining, UpgradeFrames(frame, source.UpgradeType, nextLevel)));
            }
        }

        internal static int MaxRepeats(FrameSnapshot frame, int id) =>
            (uint)id < (uint)frame.UpgradeMaxRepeats.Length ? frame.UpgradeMaxRepeats[id] : 0;

        private UpgradeState Upgrade(int id, int maxLevel, int level, bool inProgress, int remaining, int totalFrames)
        {
            UpgradeState upgrade = _researchPool.Next();
            upgrade.Kind = TechTreeItemKind.Upgrade;
            upgrade.Id = id;
            upgrade.Level = level;
            upgrade.MaxLevel = maxLevel;
            upgrade.ProgressPercent = inProgress
                ? BwapiBroodWarTables.CalculateProgressPercent(totalFrames, remaining)
                : 100d;
            upgrade.SecondsRemaining = remaining > 0
                ? (int)Math.Ceiling(remaining / 24d)
                : 0;
            upgrade.SecondsRemainingPrecise = remaining / 24d;
            upgrade.IsComplete = !inProgress;
            upgrade.IsInProgress = inProgress;
            upgrade.IsAvailable = false;
            upgrade.IsBlocked = false;
            return upgrade;
        }

        private static int UpgradeFrames(FrameSnapshot frame, int id, int level)
        {
            ushort[] bases = frame.UpgradeTimeBase;
            ushort[] factors = frame.UpgradeTimeFactor;
            if (id >= bases.Length || id >= factors.Length) return 0;
            return bases[id] + factors[id] * (level - 1);
        }

        private void AddTech(in FrameTech source, ushort[] researchTimes)
        {
            TechAvailability[source.TechType] = source.Available;
            bool researched = source.Researched == true;
            bool hasUsableProgress =
                source.InProgress == true && source.RemainingFrames.HasValue;
            if (!researched && !hasUsableProgress) return;
            int remaining = (int)(source.RemainingFrames ?? 0);
            UpgradeState value = _researchPool.Next();
            value.Kind = TechTreeItemKind.Tech;
            value.Id = source.TechType;
            value.Level = researched ? 1 : 0;
            value.MaxLevel = 1;
            value.ProgressPercent = researched
                ? 100d
                : BwapiBroodWarTables.CalculateProgressPercent(
                    source.TechType < researchTimes.Length ? researchTimes[source.TechType] : 0,
                    remaining);
            value.SecondsRemaining = remaining > 0
                ? (int)Math.Ceiling(remaining / 24d)
                : 0;
            value.SecondsRemainingPrecise = remaining / 24d;
            value.IsComplete = researched;
            value.IsInProgress = hasUsableProgress;
            value.IsAvailable = source.Available == true && !researched;
            value.IsBlocked = false;
            Researches.Add(value);
        }

        private static Race ConvertRace(byte? race) => race switch
        {
            0 => Race.Zerg,
            1 => Race.Terran,
            2 => Race.Protoss,
            _ => Race.Unknown
        };
    }
}
