using System;
using System.Collections.Generic;
using BwrApi.Native;

namespace Malco.Data
{
    internal sealed class FrameReader
    {
        private const byte UnknownByte = byte.MaxValue;
        private const ushort UnknownUShort = ushort.MaxValue;
        private const uint UnknownUInt = uint.MaxValue;
        private const ulong UnknownUnitId = ulong.MaxValue;
        private const short UnknownShort = short.MinValue;

        private readonly FrameSnapshot _snapshot = new FrameSnapshot();
        private readonly Dictionary<ulong, ushort> _spriteVisibility = new Dictionary<ulong, ushort>();
        private readonly HashSet<ulong> _selected = new HashSet<ulong>();
        private readonly List<QueueRow> _queueRows = new List<QueueRow>();
        private readonly List<CommandQueuedOrder> _queue = new List<CommandQueuedOrder>();
        private readonly List<byte> _queueIndex = new List<byte>();
        private FramePlayer[] _players = Array.Empty<FramePlayer>();
        private FrameUnit[] _units = Array.Empty<FrameUnit>();
        private FrameBullet[] _bullets = Array.Empty<FrameBullet>();
        private FrameUnitCount[] _unitCounts = Array.Empty<FrameUnitCount>();
        private FrameUpgrade[] _upgrades = Array.Empty<FrameUpgrade>();
        private FrameTech[] _techs = Array.Empty<FrameTech>();
        private ulong[] _selectionIds = Array.Empty<ulong>();
        private uint? _unitDatMatch;
        private uint? _upgradeDatMatch;
        private uint? _techDatMatch;

        public void Reset()
        {
            _unitDatMatch = null;
            _upgradeDatMatch = null;
            _techDatMatch = null;
            _snapshot.UnitTypes = UnitTypeTable.Empty;
            _snapshot.UpgradeTimeBase = Array.Empty<ushort>();
            _snapshot.UpgradeTimeFactor = Array.Empty<ushort>();
            _snapshot.UpgradeMaxRepeats = Array.Empty<byte>();
            _snapshot.TechResearchTime = Array.Empty<ushort>();
            _snapshot.TechEnergyCost = Array.Empty<ushort>();
        }

        public FrameSnapshot ReadSemantic(in BwrFrame frame)
        {
            var snapshot = _snapshot;
            snapshot.GameReady = true;
            snapshot.IsWatching = (frame.Flags & (BwrFrameFlags.Replay | BwrFrameFlags.Observer)) != 0;
            snapshot.GameFrame = checked((int)frame.GameFrame);
            snapshot.LocalPlayer = frame.LocalPlayer == UnknownByte ? -1 : frame.LocalPlayer;
            snapshot.Players = default;
            snapshot.Units = default;
            snapshot.UnitCounts = default;
            snapshot.Upgrades = default;
            snapshot.Techs = default;
            snapshot.Bullets = default;
            snapshot.SelectionIds = null;
            snapshot.ViewedPlayers = frame.Game is BwrGame game && game.Rows > 0 ? game.ViewedPlayers[0] == UnknownUShort ? (ushort)0 : game.ViewedPlayers[0] : (ushort)0;

            if (frame.Players is BwrPlayers players)
            {
                ReadOnlySpan<byte> id = players.Id;
                ReadOnlySpan<byte> race = players.Race;
                ReadOnlySpan<ushort> sharedVision = players.SharedVision;
                Grow(ref _players, id.Length);
                for (int i = 0; i < id.Length; i++)
                {
                    _players[i] = new FramePlayer
                    {
                        Id = id[i],
                        Race = race[i] == UnknownByte ? (byte?)null : race[i],
                        SharedVision = sharedVision[i] == UnknownUShort ? (ushort?)null : sharedVision[i]
                    };
                }

                snapshot.Players = new ArraySegment<FramePlayer>(_players, 0, id.Length);
            }

            if (frame.Units is BwrUnits units)
            {
                ReadUnits(units, frame.Render, snapshot);
            }

            if (frame.UnitCounts is BwrUnitCounts counts)
            {
                ReadOnlySpan<byte> player = counts.Player;
                ReadOnlySpan<ushort> type = counts.UnitType;
                ReadOnlySpan<uint> completed = counts.Completed;
                Grow(ref _unitCounts, player.Length);
                var next = 0;
                for (int i = 0; i < player.Length; i++)
                {
                    if (!Wanted(player[i], snapshot)) continue;
                    _unitCounts[next++] = new FrameUnitCount
                    {
                        Player = player[i],
                        UnitType = type[i],
                        Completed = completed[i] == UnknownUInt ? (uint?)null : completed[i]
                    };
                }

                snapshot.UnitCounts = new ArraySegment<FrameUnitCount>(_unitCounts, 0, next);
            }

            if (frame.Upgrades is BwrUpgrades upgrades)
            {
                ReadOnlySpan<byte> player = upgrades.Player;
                ReadOnlySpan<ushort> type = upgrades.UpgradeType;
                ReadOnlySpan<byte> level = upgrades.Level;
                ReadOnlySpan<byte> maxLevel = upgrades.MaxLevel;
                ReadOnlySpan<byte> inProgress = upgrades.InProgress;
                ReadOnlySpan<uint> remaining = upgrades.RemainingFrames;
                Grow(ref _upgrades, player.Length);
                var next = 0;
                for (int i = 0; i < player.Length; i++)
                {
                    if (!Wanted(player[i], snapshot)) continue;
                    _upgrades[next++] = new FrameUpgrade
                    {
                        Player = player[i],
                        UpgradeType = type[i],
                        Level = Known(level[i]),
                        MaxLevel = Known(maxLevel[i]),
                        InProgress = Flag(inProgress[i]),
                        RemainingFrames = Known(remaining[i])
                    };
                }

                snapshot.Upgrades = new ArraySegment<FrameUpgrade>(_upgrades, 0, next);
            }

            if (frame.Techs is BwrTechs techs)
            {
                ReadOnlySpan<byte> player = techs.Player;
                ReadOnlySpan<ushort> type = techs.TechType;
                ReadOnlySpan<byte> researched = techs.Researched;
                ReadOnlySpan<byte> available = techs.Available;
                ReadOnlySpan<byte> inProgress = techs.InProgress;
                ReadOnlySpan<uint> remaining = techs.RemainingFrames;
                Grow(ref _techs, player.Length);
                var next = 0;
                for (int i = 0; i < player.Length; i++)
                {
                    if (!Wanted(player[i], snapshot)) continue;
                    _techs[next++] = new FrameTech
                    {
                        Player = player[i],
                        TechType = type[i],
                        Researched = Flag(researched[i]),
                        Available = Flag(available[i]),
                        InProgress = Flag(inProgress[i]),
                        RemainingFrames = Known(remaining[i])
                    };
                }

                snapshot.Techs = new ArraySegment<FrameTech>(_techs, 0, next);
            }

            if (frame.Bullets is BwrBullets bullets)
            {
                ReadOnlySpan<ulong> id = bullets.Id;
                ReadOnlySpan<ushort> type = bullets.BulletType;
                ReadOnlySpan<short> x = bullets.X;
                ReadOnlySpan<short> y = bullets.Y;
                ReadOnlySpan<byte> removeTimer = bullets.RemoveTimer;
                ReadOnlySpan<uint> visibleTo = bullets.VisibleTo;
                Grow(ref _bullets, id.Length);
                for (int i = 0; i < id.Length; i++)
                {
                    _bullets[i] = new FrameBullet
                    {
                        Id = id[i],
                        BulletType = type[i],
                        X = x[i],
                        Y = y[i],
                        RemoveTimer = Known(removeTimer[i]),
                        VisibleTo = visibleTo[i] == UnknownUInt ? 0u : visibleTo[i]
                    };
                }

                snapshot.Bullets = new ArraySegment<FrameBullet>(_bullets, 0, id.Length);
            }

            if (_unitDatMatch != frame.MatchId && frame.DatUnits is BwrDatUnits datUnits)
            {
                snapshot.UnitTypes = new UnitTypeTable(datUnits.SpecialAbilityFlags.ToArray(), datUnits.StareditGroupFlags.ToArray());
                _unitDatMatch = frame.MatchId;
            }

            if (_upgradeDatMatch != frame.MatchId && frame.DatUpgrades is BwrDatUpgrades datUpgrades)
            {
                snapshot.UpgradeTimeBase = datUpgrades.ResearchTimeBase.ToArray();
                snapshot.UpgradeTimeFactor = datUpgrades.ResearchTimeFactor.ToArray();
                snapshot.UpgradeMaxRepeats = datUpgrades.MaxRepeats.ToArray();
                _upgradeDatMatch = frame.MatchId;
            }

            if (_techDatMatch != frame.MatchId && frame.DatTech is BwrDatTech datTech)
            {
                snapshot.TechResearchTime = datTech.ResearchTime.ToArray();
                snapshot.TechEnergyCost = datTech.EnergyCost.ToArray();
                _techDatMatch = frame.MatchId;
            }

            if (frame.Selection is BwrSelection selection)
            {
                ReadOnlySpan<ulong> ids = selection.Unit;
                if (_selectionIds.Length != ids.Length) _selectionIds = new ulong[ids.Length];
                ids.CopyTo(_selectionIds);
                snapshot.SelectionIds = _selectionIds;
            }

            return snapshot;
        }

        public void ReadCommandLines(in BwrFrame frame, SelectedCommandLines lines)
        {
            lines.Begin();
            if (frame.Selection is not BwrSelection selection || selection.Rows == 0 ||
                frame.Units is not BwrUnits units)
            {
                return;
            }

            _selected.Clear();
            foreach (ulong id in selection.Unit)
            {
                _selected.Add(id);
            }

            _queueRows.Clear();
            if (frame.Orders is BwrOrders orders)
            {
                ReadOnlySpan<ulong> unit = orders.Unit;
                ReadOnlySpan<byte> index = orders.Index;
                ReadOnlySpan<byte> order = orders.Order;
                ReadOnlySpan<short> x = orders.X;
                ReadOnlySpan<short> y = orders.Y;
                for (int i = 0; i < unit.Length; i++)
                {
                    if (!_selected.Contains(unit[i])) continue;
                    _queueRows.Add(new QueueRow
                    {
                        Unit = unit[i],
                        Index = index[i],
                        Order = new CommandQueuedOrder
                        {
                            Order = order[i],
                            X = PointX(x[i], y[i]),
                            Y = PointY(x[i], y[i])
                        }
                    });
                }
            }

            ReadOnlySpan<ulong> ids = units.Id;
            ReadOnlySpan<ushort> type = units.UnitType;
            ReadOnlySpan<short> ux = units.X;
            ReadOnlySpan<short> uy = units.Y;
            ReadOnlySpan<byte> currentOrder = units.Order;
            ReadOnlySpan<short> targetX = units.OrderTargetX;
            ReadOnlySpan<short> targetY = units.OrderTargetY;
            ReadOnlySpan<short> rallyX = units.RallyX;
            ReadOnlySpan<short> rallyY = units.RallyY;
            for (int i = 0; i < ids.Length; i++)
            {
                if (!_selected.Contains(ids[i])) continue;
                _queue.Clear();
                _queueIndex.Clear();
                for (int row = 0; row < _queueRows.Count; row++)
                {
                    if (_queueRows[row].Unit != ids[i]) continue;
                    var at = _queueIndex.Count;
                    while (at > 0 && _queueIndex[at - 1] > _queueRows[row].Index) at--;
                    _queueIndex.Insert(at, _queueRows[row].Index);
                    _queue.Insert(at, _queueRows[row].Order);
                }

                lines.AddUnit(
                    new CommandUnit
                    {
                        Id = ids[i],
                        UnitType = type[i],
                        X = ux[i],
                        Y = uy[i],
                        Order = currentOrder[i],
                        OrderTargetX = PointX(targetX[i], targetY[i]),
                        OrderTargetY = PointY(targetX[i], targetY[i]),
                        RallyX = PointX(rallyX[i], rallyY[i]),
                        RallyY = PointY(rallyX[i], rallyY[i])
                    },
                    System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_queue));
            }
        }

        // The game keeps (0,0) where an order or rally has no point.
        private static bool HasPoint(short x, short y) => x != UnknownShort && y != UnknownShort && (x != 0 || y != 0);

        private static int? PointX(short x, short y) => HasPoint(x, y) ? x : (int?)null;

        private static int? PointY(short x, short y) => HasPoint(x, y) ? y : (int?)null;

        private void ReadUnits(BwrUnits units, BwrRender? render, FrameSnapshot snapshot)
        {
            ReadOnlySpan<ulong> id = units.Id;
            ReadOnlySpan<ushort> unitType = units.UnitType;
            ReadOnlySpan<byte> owner = units.Owner;
            ReadOnlySpan<short> x = units.X;
            ReadOnlySpan<short> y = units.Y;
            ReadOnlySpan<int> hitPoints = units.HitPoints;
            ReadOnlySpan<ushort> energy = units.Energy;
            ReadOnlySpan<ushort> resources = units.Resources;
            ReadOnlySpan<byte> order = units.Order;
            ReadOnlySpan<ulong> orderTarget = units.OrderTarget;
            ReadOnlySpan<byte> cloaked = units.Cloaked;
            ReadOnlySpan<byte> inAir = units.InAir;
            ReadOnlySpan<byte> resourceGroup = units.ResourceGroup;
            ReadOnlySpan<byte> requiresDetection = units.RequiresDetection;
            ReadOnlySpan<uint> detectedBy = units.DetectedBy;
            ReadOnlySpan<byte> completed = units.Completed;
            ReadOnlySpan<byte> burrowed = units.Burrowed;
            ReadOnlySpan<byte> hallucination = units.Hallucination;
            ReadOnlySpan<byte> interruptible = units.Interruptible;
            ReadOnlySpan<byte> powered = units.Powered;
            ReadOnlySpan<byte> loaded = units.Loaded;
            ReadOnlySpan<ulong> transport = units.Transport;
            ReadOnlySpan<ulong> addon = units.Addon;
            ReadOnlySpan<ulong> nydusExit = units.NydusExit;
            ReadOnlySpan<ulong> hatchery = units.Hatchery;
            ReadOnlySpan<ulong> gasBuilding = units.GasBuilding;
            ReadOnlySpan<ushort> buildType = units.BuildType;
            ReadOnlySpan<uint> larvaFrames = units.LarvaFrames;
            ReadOnlySpan<byte> researching = units.Researching;
            ReadOnlySpan<byte> upgrading = units.Upgrading;
            ReadOnlySpan<byte> spiderMines = units.SpiderMines;
            ReadOnlySpan<byte> lockdown = units.LockdownTimer;
            ReadOnlySpan<byte> maelstrom = units.MaelstromTimer;
            ReadOnlySpan<byte> stasis = units.StasisTimer;
            ReadOnlySpan<byte> irradiate = units.IrradiateTimer;
            ReadOnlySpan<byte> plague = units.PlagueTimer;
            ReadOnlySpan<byte> ensnare = units.EnsnareTimer;
            ReadOnlySpan<byte> defenseMatrix = units.DefenseMatrixTimer;
            ReadOnlySpan<byte> parasited = units.Parasited;
            ReadOnlySpan<byte> blind = units.Blind;
            ReadOnlySpan<ushort> removeTimer = units.RemoveTimer;
            _spriteVisibility.Clear();
            if (render is BwrRender sprites)
            {
                ReadOnlySpan<ulong> spriteUnit = sprites.Unit;
                ReadOnlySpan<ushort> visibleTo = sprites.VisibleTo;
                for (int i = 0; i < spriteUnit.Length; i++) _spriteVisibility[spriteUnit[i]] = visibleTo[i] == UnknownUShort ? (ushort)0 : visibleTo[i];
            }

            Grow(ref _units, id.Length);
            var rows = _units;
            for (int i = 0; i < id.Length; i++)
            {
                ulong hatcheryId = hatchery[i];
                _spriteVisibility.TryGetValue(id[i], out var visible);
                var row = rows[i] ??= new FrameUnit();
                row.Id = id[i];
                row.UnitType = unitType[i];
                row.Owner = owner[i];
                row.X = x[i];
                row.Y = y[i];
                row.HitPoints = hitPoints[i];
                row.Energy = energy[i] == UnknownUShort ? (int?)null : energy[i];
                row.Resources = resources[i] == UnknownUShort ? (int?)null : resources[i];
                row.Order = order[i];
                row.OrderTarget = Related(orderTarget[i]);
                row.Cloaked = Flag(cloaked[i]);
                row.InAir = Flag(inAir[i]);
                row.ResourceGroup = resourceGroup[i] == UnknownByte ? 0 : resourceGroup[i];
                row.RequiresDetection = Flag(requiresDetection[i]);
                row.DetectedBy = detectedBy[i];
                row.Completed = Flag(completed[i]);
                row.Burrowed = Flag(burrowed[i]);
                row.Hallucination = Flag(hallucination[i]);
                row.Interruptible = Flag(interruptible[i]);
                row.Powered = Flag(powered[i]);
                row.Loaded = Flag(loaded[i]);
                row.Researching = Flag(researching[i]);
                row.Upgrading = Flag(upgrading[i]);
                row.Transport = Related(transport[i]);
                row.Addon = Related(addon[i]);
                row.NydusExit = Related(nydusExit[i]);
                row.GasBuilding = Related(gasBuilding[i]);
                row.HasHatcheryParent = hatcheryId == UnknownUnitId ? (bool?)null : hatcheryId != 0;
                row.Hatchery = Related(hatcheryId);
                row.BuildType = buildType[i] == UnknownUShort ? (int?)null : buildType[i];
                row.LarvaFrames = Known(larvaFrames[i]);
                row.SpiderMines = Known(spiderMines[i]);
                row.LockdownTimer = Known(lockdown[i]);
                row.MaelstromTimer = Known(maelstrom[i]);
                row.StasisTimer = Known(stasis[i]);
                row.IrradiateTimer = Known(irradiate[i]);
                row.PlagueTimer = Known(plague[i]);
                row.EnsnareTimer = Known(ensnare[i]);
                row.DefenseMatrixTimer = Known(defenseMatrix[i]);
                row.Parasited = Flag(parasited[i]);
                row.Blind = Flag(blind[i]);
                row.RemoveTimer = removeTimer[i] == UnknownUShort ? (ushort?)null : removeTimer[i];
                row.VisibleTo = visible;
            }

            snapshot.Units = new ArraySegment<FrameUnit>(rows, 0, id.Length);
        }

        private static bool Wanted(byte player, FrameSnapshot snapshot) => snapshot.IsWatching || player == snapshot.LocalPlayer;

        private static void Grow<T>(ref T[] buffer, int length)
        {
            if (buffer.Length < length) Array.Resize(ref buffer, Math.Max(length, buffer.Length * 2));
        }

        // 0 means none and the type maximum means unknown; neither names a unit.
        private static ulong Related(ulong id) => id == UnknownUnitId ? 0 : id;

        private static bool? Flag(byte value) => value switch
        {
            0 => false,
            1 => true,
            _ => null
        };

        private static byte? Known(byte value) => value == UnknownByte ? (byte?)null : value;

        private static uint? Known(uint value) => value == UnknownUInt ? (uint?)null : value;

        private struct QueueRow
        {
            public ulong Unit;
            public byte Index;
            public CommandQueuedOrder Order;
        }
    }
}
