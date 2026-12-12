using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BwrApi.Client;
using BwrApi.Native;
using Malco.Scene;

namespace Malco.Link
{
    internal delegate void TintCall(ReadOnlySpan<BwrTint> tints);

    internal sealed class TintTable
    {
        private readonly TintCall _send;
        private BwrTint[] _table = new BwrTint[64];
        private BwrTint[] _sent = new BwrTint[64];
        private int _sentCount = -1;

        public TintTable(TintCall send)
        {
            _send = send;
        }

        public void Apply(List<SceneTint> wanted)
        {
            var count = wanted.Count;
            if (_table.Length < count) _table = new BwrTint[Math.Max(_table.Length * 2, count)];
            for (var index = 0; index < count; index++) _table[index] = Tint(wanted[index]);
            var table = _table.AsSpan(0, count);
            if (_sentCount == count && MemoryMarshal.AsBytes(table).SequenceEqual(MemoryMarshal.AsBytes(_sent.AsSpan(0, count)))) return;
            (_table, _sent) = (_sent, _table);
            _sentCount = count;
            _send(table);
        }

        public void Clear()
        {
            if (_sentCount == 0) return;
            _sentCount = 0;
            _send(ReadOnlySpan<BwrTint>.Empty);
        }

        public void Forget() => _sentCount = -1;

        private static BwrTint Tint(in SceneTint wanted)
        {
            var share = Math.Clamp(wanted.Level, 1, SceneTokens.TintLevels) / (float)SceneTokens.TintLevels;
            var other = 1f + (SceneTokens.TintOtherFactor - 1f) * share;
            var tint = new BwrTint { Target = BwrShapeTarget.Unit, TargetId = wanted.Unit };
            tint.SetMultiply(1f + (SceneTokens.TintRedFactor - 1f) * share, other, other);
            return tint;
        }
    }
}
