using System;
using System.Collections.Generic;
using Malco.Data;

namespace Malco.Link
{
    internal static class TargetedUnits
    {
        public static void Collect(
            ReadOnlySpan<FrameUnit> units,
            int perspective,
            HashSet<ulong> own,
            List<ulong> result)
        {
            result.Clear();
            own.Clear();
            if (perspective < 0) return;
            for (var index = 0; index < units.Length; index++)
            {
                if (units[index].Owner == perspective && units[index].HitPoints > 0) own.Add(units[index].Id);
            }

            for (var index = 0; index < units.Length; index++)
            {
                var unit = units[index];
                var target = unit.OrderTarget;
                if (unit.Owner == perspective || !unit.Visible || unit.HitPoints <= 0 ||
                    unit.Hallucination == true || target == 0 || !own.Contains(target) ||
                    !IsAttack(unit.Order)) continue;
                result.Add(target);
            }

            result.Sort();
            var kept = 0;
            for (var index = 0; index < result.Count; index++)
            {
                if (kept > 0 && result[kept - 1] == result[index]) continue;
                result[kept++] = result[index];
            }

            result.RemoveRange(kept, result.Count - kept);
        }

        private static bool IsAttack(int order) =>
            SelectedCommandLines.TryOrderKind(order, out var kind) && kind == LineKind.Attack;
    }
}
