using System;
using System.Collections.Generic;

namespace Malco.Data
{
    internal sealed class SelectedCommandLines
    {
        private readonly List<SpatialLine> _lines = new List<SpatialLine>();
        private readonly ReusePool<SpatialLine> _pool = new ReusePool<SpatialLine>();

        public IReadOnlyList<SpatialLine> Lines => _lines;

        public void Begin()
        {
            _lines.Clear();
            _pool.Reset();
        }

        public void AddUnit(in CommandUnit unit, ReadOnlySpan<CommandQueuedOrder> queue)
        {
            if (unit.RallyX.HasValue && unit.RallyY.HasValue)
            {
                Add(unit, LineKind.Rally, 0, unit.X, unit.Y, unit.RallyX.Value, unit.RallyY.Value);
            }

            int chainX = unit.X;
            int chainY = unit.Y;
            if (unit.OrderTargetX.HasValue && unit.OrderTargetY.HasValue &&
                TryOrderKind(unit.Order, out var currentKind))
            {
                Add(unit, currentKind, 0, chainX, chainY,
                    unit.OrderTargetX.Value, unit.OrderTargetY.Value);
                chainX = unit.OrderTargetX.Value;
                chainY = unit.OrderTargetY.Value;
            }

            int sequence = 1;
            foreach (CommandQueuedOrder queued in queue)
            {
                if (!queued.X.HasValue || !queued.Y.HasValue ||
                    !TryOrderKind(queued.Order, out var queuedKind))
                {
                    break;
                }

                Add(unit, queuedKind, sequence, chainX, chainY,
                    queued.X.Value, queued.Y.Value);
                chainX = queued.X.Value;
                chainY = queued.Y.Value;
                sequence++;
            }
        }

        internal static bool TryOrderKind(int id, out LineKind kind)
        {
            bool attack = id is 8 or 9 or 10 or 11 or 12 or 14 or 19 or 21 or 22
                or 53 or 54 or 56 or 59 or 60 or 61 or 64 or 65 or 100;
            bool patrol = id is 152 or 159;
            bool resource = id is >= 79 and <= 90;
            bool build = id is 25 or 26 or 30 or 31 or 32 or 33 or 37 or 44 or 46;
            bool spell = id is 20 or 27 or 28 or 105 or 106 or 113 or 114 or 115
                or 119 or 120 or 121 or 122 or 125 or 126 or 127 or 128 or 129
                or 132 or 137 or 138 or 139 or 140 or 141 or 142 or 143 or 144
                or 145 or 146 or 147 or 148 or 149
                or 176 or 177 or 180 or 181 or 182 or 183 or 184 or 185 or 186;
            bool move = id is 6 or 13 or 34 or 35 or 47 or 49 or 50 or 51 or 58
                or 66 or 69 or 70 or 71 or 74 or 77 or 92 or 94 or 112 or 133
                or 134 or 135 or 166;
            kind = attack ? LineKind.Attack
                : patrol ? LineKind.Patrol
                : resource ? LineKind.Resource
                : build ? LineKind.Build
                : spell ? LineKind.Spell
                : LineKind.Move;
            return attack || patrol || resource || build || spell || move;
        }

        private void Add(
            in CommandUnit unit,
            LineKind kind,
            int sequence,
            int sourceX,
            int sourceY,
            int targetX,
            int targetY)
        {
            var line = _pool.Next();
            line.Set(
                unit.Id,
                unit.UnitType,
                kind,
                sequence,
                sourceX,
                sourceY,
                targetX,
                targetY);
            _lines.Add(line);
        }
    }
}
