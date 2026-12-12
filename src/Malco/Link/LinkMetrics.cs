using System;
using System.Diagnostics;
using System.Globalization;
using Malco.Diagnostics;

namespace Malco.Link
{
    internal sealed class LinkMetrics
    {
        private static readonly long Interval = Stopwatch.Frequency * 60;
        private long _windowStart = Stopwatch.GetTimestamp();
        private int _frames;
        private int _sends;
        private long _readTicks;
        private long _readMax;
        private long _buildTicks;
        private long _buildMax;
        private long _sendTicks;
        private long _sendMax;
        private long _shapes;
        private int _shapesMax;
        private long _modelBytes;
        private long _sceneBytes;

        public void Frame(long readTicks, long modelBytes, long buildTicks, long sceneBytes, int shapes)
        {
            _frames++;
            Add(ref _readTicks, ref _readMax, readTicks);
            Add(ref _buildTicks, ref _buildMax, buildTicks);
            _modelBytes += modelBytes;
            _sceneBytes += sceneBytes;
            _shapes += shapes;
            _shapesMax = Math.Max(_shapesMax, shapes);
        }

        public void Sent(long sendTicks)
        {
            _sends++;
            Add(ref _sendTicks, ref _sendMax, sendTicks);
        }

        public void Flush(bool force = false)
        {
            var now = Stopwatch.GetTimestamp();
            if (!force && now - _windowStart < Interval) return;
            if (_frames > 0)
            {
                var seconds = (now - _windowStart) / (double)Stopwatch.Frequency;
                AppLog.Info(string.Format(
                    CultureInfo.InvariantCulture,
                    "perf {0:0}s frames={1} sends={2} read={3:0.000}/{4:0.000}ms build={5:0.000}/{6:0.000}ms send={7:0.000}/{8:0.000}ms shapes={9:0}/{10} alloc model={11:0}B scene={12:0}B per frame",
                    seconds,
                    _frames,
                    _sends,
                    Milliseconds(_readTicks) / _frames,
                    Milliseconds(_readMax),
                    Milliseconds(_buildTicks) / _frames,
                    Milliseconds(_buildMax),
                    _sends == 0 ? 0d : Milliseconds(_sendTicks) / _sends,
                    Milliseconds(_sendMax),
                    _shapes / (double)_frames,
                    _shapesMax,
                    _modelBytes / (double)_frames,
                    _sceneBytes / (double)_frames));
            }

            _windowStart = now;
            _frames = 0;
            _sends = 0;
            _readTicks = _readMax = _buildTicks = _buildMax = _sendTicks = _sendMax = 0;
            _shapes = 0;
            _shapesMax = 0;
            _modelBytes = _sceneBytes = 0;
        }

        private static void Add(ref long total, ref long max, long value)
        {
            total += value;
            if (value > max) max = value;
        }

        private static double Milliseconds(long ticks) => ticks * 1000d / Stopwatch.Frequency;
    }
}
