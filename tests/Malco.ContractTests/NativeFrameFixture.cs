using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BwrApi.Native;

namespace Malco.ContractTests
{
    internal sealed unsafe class NativeFrameFixture : IDisposable
    {
        private const int MapTiles = 128;
        private readonly List<nint> _blocks = new List<nint>();
        private readonly Dictionary<string, Table> _tables = new Dictionary<string, Table>();
        private readonly byte* _header;
        private readonly Random _random = new Random(7);
        public BwrFrame Frame;

        public NativeFrameFixture(int unitCount, int playerCount = 3, bool replay = false)
        {
            UnitCount = unitCount;
            var units = Allocate<BwrUnits>("_units", unitCount);
            FillUnits(units, unitCount);
            var players = Allocate<BwrPlayers>("_players", playerCount);
            for (var index = 0; index < playerCount; index++)
            {
                players.Column<byte>("id")[index] = (byte)index;
                players.Column<byte>("race")[index] = (byte)(index == 0 ? 0 : 1 + index % 2);
            }

            var counts = Allocate<BwrUnitCounts>("_unit_counts", playerCount * 12);
            for (var index = 0; index < counts.Rows; index++)
            {
                counts.Column<byte>("player")[index] = (byte)(index / 12);
                counts.Column<ushort>("unit_type")[index] = (ushort)(new[] { 35, 37, 41, 42, 43, 45, 131, 132, 149, 138, 139, 140 }[index % 12]);
                counts.Column<uint>("completed")[index] = (uint)(1 + index % 9);
            }

            var upgrades = Allocate<BwrUpgrades>("_upgrades", playerCount * 61);
            for (var index = 0; index < upgrades.Rows; index++)
            {
                var type = index % 61;
                upgrades.Column<byte>("player")[index] = (byte)(index / 61);
                upgrades.Column<ushort>("upgrade_type")[index] = (ushort)type;
                upgrades.Column<byte>("level")[index] = (byte)(type < 16 ? type % 3 : type % 2);
                upgrades.Column<byte>("max_level")[index] = (byte)(type < 16 ? 3 : 1);
                upgrades.Column<byte>("in_progress")[index] = (byte)(index == 3 || index == 12 ? 1 : 0);
                upgrades.Column<uint>("remaining_frames")[index] = (uint)(index == 3 || index == 12 ? 900 : 0);
            }

            var techs = Allocate<BwrTechs>("_techs", playerCount * 44);
            for (var index = 0; index < techs.Rows; index++)
            {
                var type = index % 44;
                techs.Column<byte>("player")[index] = (byte)(index / 44);
                techs.Column<ushort>("tech_type")[index] = (ushort)type;
                techs.Column<byte>("researched")[index] = (byte)(type % 3 == 0 ? 1 : 0);
                techs.Column<byte>("available")[index] = 1;
                techs.Column<byte>("in_progress")[index] = (byte)(index == 5 ? 1 : 0);
                techs.Column<uint>("remaining_frames")[index] = (uint)(index == 5 ? 700 : 0);
            }

            var bullets = Allocate<BwrBullets>("_bullets", 12);
            for (var index = 0; index < bullets.Rows; index++)
            {
                bullets.Column<ulong>("id")[index] = (ulong)(index + 1);
                bullets.Column<ushort>("bullet_type")[index] = (ushort)(index < 2 ? 157 : 3);
                bullets.Column<short>("x")[index] = (short)(900 + index * 40);
                bullets.Column<short>("y")[index] = 900;
                bullets.Column<byte>("remove_timer")[index] = 40;
                bullets.Column<uint>("visible_to")[index] = 1;
            }

            var render = Allocate<BwrRender>("_render", unitCount);
            var unitIds = units.Column<ulong>("id");
            for (var index = 0; index < unitCount; index++)
            {
                render.Column<ulong>("unit")[index] = unitIds[index];
                render.Column<ushort>("visible_to")[index] = (ushort)(index % 5 == 0 ? 3 : 1);
            }

            var selection = Allocate<BwrSelection>("_selection", 12);
            var selected = selection.Column<ulong>("unit");
            for (var index = 0; index < selected.Length; index++) selected[index] = Id(SelectedFirst + index);

            var orders = Allocate<BwrOrders>("_orders", 36);
            for (var index = 0; index < orders.Rows; index++)
            {
                orders.Column<ulong>("unit")[index] = Id(SelectedFirst + index / 3);
                orders.Column<byte>("index")[index] = (byte)(index % 3);
                orders.Column<byte>("order")[index] = (byte)(index % 2 == 0 ? 6 : 10);
                orders.Column<short>("x")[index] = (short)(1000 + index * 8);
                orders.Column<short>("y")[index] = (short)(1100 + index * 4);
            }

            var viewport = Allocate<BwrViewport>("_viewport", 1);
            viewport.Column<int>("x")[0] = 600;
            viewport.Column<int>("y")[0] = 600;
            viewport.Column<int>("width")[0] = 640;
            viewport.Column<int>("height")[0] = 400;
            viewport.Column<int>("render_width")[0] = 1920;
            viewport.Column<int>("render_height")[0] = 1080;
            viewport.Column<int>("screen_height")[0] = 480;
            viewport.Column<float>("zoom")[0] = 1f;

            var game = Allocate<BwrGame>("_game", 1);
            game.Column<byte>("paused")[0] = 0;

            var datUpgrades = Allocate<BwrDatUpgrades>("_dat_upgrades", 61);
            for (var index = 0; index < 61; index++) datUpgrades.Column<ushort>("icon")[index] = (ushort)index;
            var datTech = Allocate<BwrDatTech>("_dat_tech", 47);
            for (var index = 0; index < 47; index++) datTech.Column<ushort>("icon")[index] = (ushort)index;

            _header = (byte*)Block(Unsafe.SizeOf<BwrFrame>());
            WriteHeader<uint>("Size", (uint)Unsafe.SizeOf<BwrFrame>());
            WriteHeader<ulong>("Sequence", 1);
            WriteHeader<ulong>("Sources", ulong.MaxValue);
            WriteHeader<uint>("MatchId", 1);
            WriteHeader<uint>("GameFrame", 1000);
            WriteHeader<ushort>("MapWidth", MapTiles);
            WriteHeader<ushort>("MapHeight", MapTiles);
            WriteHeader<byte>("LocalPlayer", replay ? (byte)255 : (byte)0);
            WriteHeader<uint>("Flags", replay ? (uint)BwrFrameFlags.Replay : 0u);
            foreach (var pair in _tables) Write(pair.Key, pair.Value.Pointer);
            Frame = Unsafe.Read<BwrFrame>(_header);
        }

        public int UnitCount { get; }

        private int SelectedFirst { get; set; }

        public void Tick(int step)
        {
            var units = _tables["_units"];
            var x = units.Column<short>("x");
            var hp = units.Column<int>("hit_points");
            var timer = units.Column<byte>("ensnare_timer");
            var type = units.Column<ushort>("unit_type");
            var owner = units.Column<byte>("owner");
            var order = units.Column<byte>("order");
            var resources = units.Column<ushort>("resources");
            var orderTargetX = units.Column<short>("order_target_x");
            var orderTargetY = units.Column<short>("order_target_y");
            var pattern = new byte[] { 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 23, 6, 79, 151 };
            for (var index = 0; index < x.Length; index++)
            {
                if (index % 3 == 0) x[index] = (short)(x[index] + (step % 2 == 0 ? 1 : -1));
                if (index % 7 == 0) hp[index] = 25600 - step % 100;
                if (index % 11 == 0) timer[index] = (byte)(step % 40);
                if (type[index] == 41 && owner[index] == 0)
                {
                    order[index] = pattern[(index + step / 3) % pattern.Length];
                    if (order[index] == 79 || order[index] == 80)
                    {
                        orderTargetX[index] = (short)(800 + 190);
                        orderTargetY[index] = 800;
                    }
                }

                if (type[index] == 176 && step > 40 && index % 5 == 0) resources[index] = (ushort)(step > 120 ? 0 : 900);
            }
        }

        public void Churn(int step, int count)
        {
            var id = _tables["_units"].Column<ulong>("id");
            for (var index = 0; index < count && index < id.Length; index++)
            {
                id[id.Length - 1 - index] = Id(100000 + step * count + index);
            }
        }

        private ulong Id(int index) => (ulong)(index + 1) | (1UL << 16);

        private void FillUnits(Table table, int count)
        {
            var id = table.Ptr<ulong>("id");
            var type = table.Ptr<ushort>("unit_type");
            var owner = table.Ptr<byte>("owner");
            var x = table.Ptr<short>("x");
            var y = table.Ptr<short>("y");
            var hp = table.Ptr<int>("hit_points");
            var energy = table.Ptr<ushort>("energy");
            var resources = table.Ptr<ushort>("resources");
            var order = table.Ptr<byte>("order");
            var orderTarget = table.Ptr<ulong>("order_target");
            var orderTargetX = table.Ptr<short>("order_target_x");
            var orderTargetY = table.Ptr<short>("order_target_y");
            var secondary = table.Ptr<byte>("secondary_order");
            var requiresDetection = table.Ptr<byte>("requires_detection");
            var detectedBy = table.Ptr<uint>("detected_by");
            var completed = table.Ptr<byte>("completed");
            var burrowed = table.Ptr<byte>("burrowed");
            var hallucination = table.Ptr<byte>("hallucination");
            var interruptible = table.Ptr<byte>("interruptible");
            var powered = table.Ptr<byte>("powered");
            var loaded = table.Ptr<byte>("loaded");
            var transport = table.Ptr<ulong>("transport");
            var addon = table.Ptr<ulong>("addon");
            var hatchery = table.Ptr<ulong>("hatchery");
            var gas = table.Ptr<ulong>("gas_building");
            var buildType = table.Ptr<ushort>("build_type");
            var larva = table.Ptr<uint>("larva_frames");
            var researching = table.Ptr<byte>("researching");
            var upgrading = table.Ptr<byte>("upgrading");
            var spiderMines = table.Ptr<byte>("spider_mines");
            var lockdown = table.Ptr<byte>("lockdown_timer");
            var removeTimer = table.Ptr<ushort>("remove_timer");
            var rallyX = table.Ptr<short>("rally_x");
            var rallyY = table.Ptr<short>("rally_y");
            var ensnare = table.Ptr<byte>("ensnare_timer");
            var irradiate = table.Ptr<byte>("irradiate_timer");

            for (var index = 0; index < count; index++)
            {
                id[index] = Id(index);
                hp[index] = 25600;
                energy[index] = ushort.MaxValue;
                resources[index] = ushort.MaxValue;
                order[index] = 23;
                orderTarget[index] = 0;
                secondary[index] = 0;
                detectedBy[index] = uint.MaxValue;
                completed[index] = 1;
                interruptible[index] = 1;
                powered[index] = 1;
                buildType[index] = ushort.MaxValue;
                larva[index] = uint.MaxValue;
                spiderMines[index] = byte.MaxValue;
                removeTimer[index] = ushort.MaxValue;
                rallyX[index] = short.MinValue;
                rallyY[index] = short.MinValue;
                orderTargetX[index] = short.MinValue;
                orderTargetY[index] = short.MinValue;
            }

            var next = 0;
            void Put(int unitType, int unitOwner, int px, int py, Action<int> more = null)
            {
                if (next >= count) return;
                var index = next++;
                type[index] = (ushort)unitType;
                owner[index] = (byte)unitOwner;
                x[index] = (short)px;
                y[index] = (short)py;
                more?.Invoke(index);
            }

            var bases = new[] { (800, 800), (2400, 1600) };
            var hatcheries = new List<int>();
            var gasBuildings = new List<int>();
            foreach (var (bx, by) in bases)
            {
                var hatchery0 = next;
                hatcheries.Add(hatchery0);
                Put(bx == 800 ? 131 : 132, 0, bx, by, i => { larva[i] = 120; rallyX[i] = (short)(bx + 100); rallyY[i] = (short)(by + 60); });
                for (var patch = 0; patch < 10; patch++)
                {
                    var angle = patch * Math.PI / 6 + 3.4;
                    Put(176, 11, bx + (int)(Math.Cos(angle) * 190), by + (int)(Math.Sin(angle) * 190), i => resources[i] = 1500);
                }

                gasBuildings.Add(next);
                Put(149, 0, bx + 150, by - 150, i => { });
                Put(188, 11, bx - 150, by - 150, i => resources[i] = 5000);
                for (var larvaIndex = 0; larvaIndex < 3; larvaIndex++)
                {
                    var h = hatchery0;
                    Put(35, 0, bx + larvaIndex * 12, by + 40, i => hatchery[i] = Id(h));
                }
            }

            var tech = new[] { 142, 139, 139, 135, 138, 141, 136, 143 };
            for (var index = 0; index < tech.Length; index++)
            {
                var busy = index == 1;
                Put(tech[index], 0, 600 + index * 40, 500, i => researching[i] = (byte)(busy ? 1 : 0));
            }

            SelectedFirst = next;
            for (var index = 0; index < 12; index++)
            {
                Put(37, 0, 1000 + index * 6, 1200 + index * 3, i =>
                {
                    order[i] = 6;
                    orderTarget[i] = 0;
                    orderTargetX[i] = (short)(1500 + i);
                    orderTargetY[i] = (short)(1500 + i);
                });
            }

            var overlords = new List<int>();
            for (var index = 0; index < 4; index++)
            {
                overlords.Add(next);
                Put(42, 0, 1200 + index * 40, 700);
            }

            for (var index = 0; index < 8; index++)
            {
                var o = overlords[index % overlords.Count];
                Put(41, 0, 1200, 700, i => { loaded[i] = 1; transport[i] = Id(o); });
            }

            Put(45, 0, 900, 900, i => energy[i] = 100 * 256);
            Put(46, 0, 920, 900, i => energy[i] = 150 * 256);
            Put(43, 0, 1100, 900);
            Put(43, 0, 1130, 900);

            var drone = 0;
            while (next < count * 55 / 100)
            {
                var b = bases[drone % bases.Length];
                var worker = drone;
                Put(41, 0, b.Item1 + 60 + drone % 7 * 8, b.Item2 + 20 + drone % 5 * 8, i =>
                {
                    var phase = worker % 5;
                    order[i] = (byte)(phase == 0 ? 82 : phase == 4 ? 23 : 80 + phase % 3 + 5 * (phase / 2));
                    orderTargetX[i] = (short)(b.Item1 + 190);
                    orderTargetY[i] = (short)(b.Item2);
                    if (phase == 0) gas[i] = Id(gasBuildings[worker % gasBuildings.Count]);
                });
                drone++;
            }

            for (var index = 0; index < 8 && next < count; index++)
            {
                Put(37, 0, 1400 + index * 20, 1000, i => { burrowed[i] = 1; requiresDetection[i] = 1; detectedBy[i] = 1; });
            }

            var enemy = 0;
            while (next < count)
            {
                var kind = enemy++ % 4;
                Put(kind == 0 ? 37 : kind == 1 ? 0 : kind == 2 ? 7 : 61, 1, 1500 + enemy * 3 % 800, 1500 + enemy * 7 % 800, i =>
                {
                    order[i] = (byte)(kind == 0 ? 10 : 3);
                    orderTarget[i] = kind == 0 ? Id(SelectedFirst + enemy % 12) : 0;
                    ensnare[i] = (byte)(enemy % 5 == 0 ? 10 : 0);
                    irradiate[i] = (byte)(enemy % 9 == 0 ? 30 : 0);
                    lockdown[i] = (byte)(enemy % 13 == 0 ? 20 : 0);
                });
            }

            _ = upgrading;
            _ = hallucination;
        }

        private Table Allocate<T>(string pointerName, int rows) where T : unmanaged
        {
            var table = new Table(this, typeof(T), rows);
            _tables[pointerName] = table;
            return table;
        }

        private void Write(string pointerName, nint value)
        {
            var offset = (int)Marshal.OffsetOf<BwrFrame>(pointerName);
            *(nint*)(_header + offset) = value;
        }

        private void WriteHeader<T>(string field, T value) where T : unmanaged
        {
            var offset = (int)Marshal.OffsetOf<BwrFrame>(field);
            *(T*)(_header + offset) = value;
        }

        private nint Block(int bytes)
        {
            var block = (nint)NativeMemory.AllocZeroed((nuint)Math.Max(bytes, 16));
            _blocks.Add(block);
            return block;
        }

        public void Dispose()
        {
            foreach (var block in _blocks) NativeMemory.Free((void*)block);
            _blocks.Clear();
        }

        private sealed class Table
        {
            private readonly Dictionary<string, nint> _columns = new Dictionary<string, nint>();
            private readonly int _rows;

            public Table(NativeFrameFixture owner, Type type, int rows)
            {
                _rows = rows;
                Pointer = owner.Block(Marshal.SizeOf<nint>() * 200);
                *(nuint*)Pointer = (nuint)rows;
                foreach (var field in type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (!field.FieldType.IsPointer) continue;
                    var element = field.FieldType.GetElementType();
                    var size = (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf)).MakeGenericMethod(element).Invoke(null, null);
                    var column = owner.Block(size * Math.Max(rows, 1));
                    var offset = (int)Marshal.OffsetOf(type, field.Name);
                    *(nint*)(Pointer + offset) = column;
                    _columns[field.Name.TrimStart('_')] = column;
                }
            }

            public nint Pointer { get; }

            public int Rows => _rows;

            public Span<T> Column<T>(string name) where T : unmanaged => new Span<T>((void*)_columns[name], _rows);

            public T* Ptr<T>(string name) where T : unmanaged => (T*)_columns[name];
        }
    }
}
