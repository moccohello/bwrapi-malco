using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace Malco.Telemetry
{
    internal sealed class AtomicTelemetryQueue
    {
        private readonly string _path;
        private readonly TelemetryPolicy _policy;

        public AtomicTelemetryQueue(string path, TelemetryPolicy policy)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        }

        public bool Append(IEnumerable<TelemetryEvent> incoming)
        {
            return WithMutex(() =>
            {
                var events = ReadUnsafe(_path);
                AddBounded(events, incoming);
                Trim(events);
                WriteUnsafe(events);
            });
        }

        public IReadOnlyList<TelemetryEvent> PeekBatch(int maximumEvents)
        {
            if (maximumEvents <= 0) return Array.Empty<TelemetryEvent>();
            var result = Array.Empty<TelemetryEvent>();
            WithMutex(() => result = ReadUnsafe(_path).Take(Math.Min(maximumEvents, _policy.MaxBatchEvents)).ToArray());
            return result;
        }

        public bool RemoveById(IEnumerable<string> ids)
        {
            var set = new HashSet<string>(ids ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            if (set.Count == 0) return true;
            return WithMutex(() =>
            {
                var events = ReadUnsafe(_path);
                events.RemoveAll(item => set.Contains(item.EventId));
                WriteUnsafe(events);
            });
        }

        private void AddBounded(List<TelemetryEvent> events, IEnumerable<TelemetryEvent> incoming)
        {
            foreach (var item in incoming ?? Enumerable.Empty<TelemetryEvent>())
            {
                if (item != null && item.Json.Length <= _policy.MaxEventBytes) events.Add(item);
            }
        }

        private List<TelemetryEvent> ReadUnsafe(string path)
        {
            var events = new List<TelemetryEvent>();
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > _policy.MaxQueueBytes) return events;
                using (var document = JsonDocument.Parse(File.ReadAllBytes(path)))
                {
                    if (document.RootElement.ValueKind != JsonValueKind.Array) return events;
                    foreach (var element in document.RootElement.EnumerateArray())
                    {
                        if (TelemetryEvent.TryFromElement(element, out var item) && item.Json.Length <= _policy.MaxEventBytes)
                            events.Add(item);
                    }
                }
            }
            catch
            {
                events.Clear();
            }
            return events;
        }

        private void Trim(List<TelemetryEvent> events)
        {
            long bytes = 2 + Math.Max(0, events.Count - 1);
            foreach (var item in events) bytes += item.Json.Length;
            var drop = 0;
            while (drop < events.Count && (events.Count - drop > _policy.MaxPendingEvents || bytes > _policy.MaxQueueBytes))
            {
                bytes -= events[drop].Json.Length + 1;
                drop++;
            }
            if (drop != 0) events.RemoveRange(0, drop);
        }

        private void WriteUnsafe(List<TelemetryEvent> events)
        {
            if (events.Count == 0)
            {
                TryDelete(_path);
                return;
            }
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            var temporaryPath = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    stream.WriteByte((byte)'[');
                    for (var i = 0; i < events.Count; i++)
                    {
                        if (i != 0) stream.WriteByte((byte)',');
                        stream.Write(events[i].Json, 0, events[i].Json.Length);
                    }
                    stream.WriteByte((byte)']');
                    stream.Flush(true);
                }
                File.Move(temporaryPath, _path, true);
            }
            finally
            {
                TryDelete(temporaryPath);
            }
        }

        private bool WithMutex(Action action)
        {
            try
            {
                using (var mutex = new Mutex(false, _policy.QueueMutexName))
                {
                    var acquired = false;
                    try
                    {
                        try { acquired = mutex.WaitOne(_policy.MutexWaitMilliseconds); }
                        catch (AbandonedMutexException) { acquired = true; }
                        if (!acquired) return false;
                        action();
                        return true;
                    }
                    finally
                    {
                        if (acquired) mutex.ReleaseMutex();
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }
    }
}
