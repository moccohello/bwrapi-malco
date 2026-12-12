using System;
using System.Collections.Generic;

namespace Malco.Data
{
    internal sealed class ReusePool<T> where T : class, new()
    {
        private readonly List<T> _items = new List<T>();
        private int _used;

        public void Reset() => _used = 0;

        public T Next()
        {
            if (_used == _items.Count) _items.Add(new T());
            return _items[_used++];
        }
    }

    internal static class StableSort
    {
        public static void Sort<T>(List<T> list, Comparison<T> comparison)
        {
            for (var index = 1; index < list.Count; index++)
            {
                var item = list[index];
                var low = 0;
                var high = index;
                while (low < high)
                {
                    var middle = (low + high) >> 1;
                    if (comparison(list[middle], item) > 0) high = middle;
                    else low = middle + 1;
                }

                if (low == index) continue;
                for (var position = index; position > low; position--) list[position] = list[position - 1];
                list[low] = item;
            }
        }
    }

    internal readonly struct MapPoint
    {
        public MapPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X { get; }

        public int Y { get; }

        public long Key => ((long)X << 32) | (uint)Y;
    }
}
