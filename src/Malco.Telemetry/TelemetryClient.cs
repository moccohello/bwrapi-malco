using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Malco.Telemetry
{
    public sealed class TelemetryClient : IDisposable
    {
        private const string DataDirectoryName = "data";
        private const int MaxErrorCount = 10000;
        private const int MaxGameSeconds = 86400;

        private readonly TelemetryPolicy _policy;
        private readonly AtomicTelemetryQueue _queue;
        private readonly InstallationIdStore _installationId;
        private readonly TelemetryTransport _transport;
        private readonly ConcurrentQueue<TelemetryEvent> _incoming = new ConcurrentQueue<TelemetryEvent>();
        private readonly List<TelemetryEvent> _unwritten = new List<TelemetryEvent>();
        private readonly int[] _errorCounts = new int[TelemetryNames.ErrorKindCount];
        private readonly SemaphoreSlim _wake = new SemaphoreSlim(0);
        private readonly CancellationTokenSource _stopping = new CancellationTokenSource();
        private readonly Task _worker;
        private readonly string _clientVersion;
        private readonly bool _versionIsValid;
        private string _cachedInstallId;
        private long _nextErrorFlushTick;
        private int _incomingCount;
        private int _disposed;

        internal TelemetryClient(TelemetryPolicy policy, string dataDirectory, string clientVersion, HttpMessageHandler handler = null)
        {
            _policy = policy;
            _clientVersion = clientVersion ?? string.Empty;
            _versionIsValid = TelemetryValues.IsVersion(_clientVersion);
            _queue = new AtomicTelemetryQueue(Path.Combine(dataDirectory, policy.QueueFileName), policy);
            _installationId = new InstallationIdStore(Path.Combine(dataDirectory, policy.InstallationIdFileName));
            _transport = new TelemetryTransport(policy, handler);
            _nextErrorFlushTick = Environment.TickCount64 + policy.ErrorFlushSeconds * 1000L;
            _worker = Task.Run(WorkerLoop);
        }

        public static TelemetryClient TryCreate(string dataDirectory, string clientVersion)
        {
            try
            {
                return new TelemetryClient(new TelemetryPolicy(), dataDirectory, clientVersion);
            }
            catch
            {
                return null;
            }
        }

        public static TelemetryClient TryCreateForInstallRoot(string installRoot, string clientVersion)
        {
            if (string.IsNullOrWhiteSpace(installRoot)) return null;
            return TryCreate(Path.Combine(installRoot, DataDirectoryName), clientVersion);
        }

        public void TrackAppStarted(string language, bool viaLauncher, TelemetryRunMode runMode)
        {
            var mode = TelemetryNames.Of(runMode);
            if (!_versionIsValid || !TelemetryValues.IsLanguage(language) || mode == null) return;
            Track("app_started", w =>
            {
                w.WriteString("app_version", _clientVersion);
                w.WriteString("language", language);
                w.WriteBoolean("via_launcher", viaLauncher);
                w.WriteString("run_mode", mode);
            });
        }

        public void TrackGameAttached(TelemetryGameBits gameBits, TimeSpan elapsed)
        {
            var bits = TelemetryNames.Of(gameBits);
            if (!_versionIsValid || bits == null || gameBits == TelemetryGameBits.Unknown) return;
            var time = TelemetryNames.AttachTime(elapsed);
            Track("game_attached", w =>
            {
                w.WriteString("app_version", _clientVersion);
                w.WriteString("game_bits", bits);
                w.WriteString("attach_time", time);
            });
        }

        public void TrackAttachFailed(TelemetryGameBits gameBits, TimeSpan elapsed, TelemetryAttachFailure failure)
        {
            WriteAttachFailed(gameBits, elapsed, failure, null, null);
        }

        public void TrackUnsupportedGameBuild(TelemetryGameBits gameBits, TimeSpan elapsed, uint imageSize, uint buildTimestamp)
        {
            WriteAttachFailed(gameBits, elapsed, TelemetryAttachFailure.UnsupportedGameBuild, imageSize, buildTimestamp);
        }

        private void WriteAttachFailed(TelemetryGameBits gameBits, TimeSpan elapsed, TelemetryAttachFailure failure, uint? imageSize, uint? buildTimestamp)
        {
            var bits = TelemetryNames.Of(gameBits);
            var reason = TelemetryNames.Of(failure);
            if (!_versionIsValid || bits == null || reason == null) return;
            var time = TelemetryNames.AttachTime(elapsed);
            Track("attach_failed", w =>
            {
                w.WriteString("app_version", _clientVersion);
                w.WriteString("game_bits", bits);
                w.WriteString("attach_time", time);
                w.WriteString("failure", reason);
                if (imageSize.HasValue) w.WriteString("image_size", imageSize.Value.ToString("x8"));
                if (buildTimestamp.HasValue) w.WriteString("build_timestamp", buildTimestamp.Value.ToString("x8"));
            });
        }

        public void TrackGameStarted(
            string gameSessionId,
            string race,
            TelemetryGameSettings settings,
            TelemetryMatchKind? matchKind,
            IEnumerable<TelemetryFeature> enabledFeatures)
        {
            if (!InstallationIdStore.TryNormalizeUuidV4(gameSessionId, out var canonical)) return;
            if ((race != "terran" && race != "zerg" && race != "protoss") || settings == null) return;
            var match = matchKind.HasValue ? TelemetryNames.Of(matchKind.Value) : null;
            if (matchKind.HasValue && match == null) return;
            string[] features = null;
            if (enabledFeatures != null)
            {
                features = enabledFeatures
                    .Select(TelemetryNames.Of)
                    .Where(name => name != null)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray();
            }
            Track("game_started", w =>
            {
                w.WriteString("game_session_id", canonical);
                w.WriteString("race", race);
                w.WriteString("app_version", _clientVersion);
                w.WriteStartObject("settings");
                settings.Write(w);
                w.WriteEndObject();
                if (match != null) w.WriteString("match_kind", match);
                if (features != null)
                {
                    w.WriteStartArray("enabled_features");
                    foreach (var feature in features) w.WriteStringValue(feature);
                    w.WriteEndArray();
                }
            });
        }

        public void TrackGameEnded(string gameSessionId, TimeSpan duration)
        {
            if (!InstallationIdStore.TryNormalizeUuidV4(gameSessionId, out var canonical)) return;
            var seconds = (int)Math.Min(MaxGameSeconds, Math.Max(0, Math.Floor(duration.TotalSeconds)));
            Track("game_ended", w =>
            {
                w.WriteString("game_session_id", canonical);
                w.WriteNumber("duration_seconds", seconds);
            });
        }

        public void TrackError(TelemetryErrorKind kind)
        {
            var index = (int)kind;
            if (Volatile.Read(ref _disposed) != 0 || index < 0 || index >= _errorCounts.Length) return;
            Interlocked.Increment(ref _errorCounts[index]);
        }

        public void TrackUpdateResult(string fromVersion, string toVersion, TelemetryUpdateResult result, bool required)
        {
            var name = TelemetryNames.Of(result);
            if (name == null || !TelemetryValues.IsVersion(fromVersion) || !TelemetryValues.IsVersion(toVersion)) return;
            Track("update_result", w =>
            {
                w.WriteString("from_version", fromVersion);
                w.WriteString("to_version", toVersion);
                w.WriteString("result", name);
                w.WriteBoolean("required", required);
            });
        }

        private void Track(string eventName, Action<Utf8JsonWriter> writeProperties)
        {
            if (Volatile.Read(ref _disposed) != 0) return;
            TelemetryEvent item;
            try
            {
                item = TelemetryEvent.Create(eventName, writeProperties);
            }
            catch
            {
                return;
            }
            var nextCount = Interlocked.Increment(ref _incomingCount);
            if (nextCount > _policy.MaxInMemoryEvents)
            {
                Interlocked.Decrement(ref _incomingCount);
                return;
            }
            _incoming.Enqueue(item);
            Wake();
        }

        private void Wake()
        {
            try
            {
                if (_wake.CurrentCount == 0) _wake.Release();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private async Task WorkerLoop()
        {
            var retryMs = _policy.RetryMinSeconds * 1000L;
            var blockedUntil = 0L;
            while (!_stopping.IsCancellationRequested)
            {
                try
                {
                    Collect(false);
                    if (Environment.TickCount64 >= blockedUntil)
                    {
                        if (await SendPendingAsync(_stopping.Token).ConfigureAwait(false))
                        {
                            retryMs = _policy.RetryMinSeconds * 1000L;
                        }
                        else
                        {
                            blockedUntil = Environment.TickCount64 + retryMs;
                            retryMs = Math.Min(_policy.RetryMaxSeconds * 1000L, retryMs * 2);
                        }
                    }
                }
                catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
                {
                    break;
                }
                catch
                {
                    blockedUntil = Environment.TickCount64 + retryMs;
                    retryMs = Math.Min(_policy.RetryMaxSeconds * 1000L, retryMs * 2);
                }

                var now = Environment.TickCount64;
                var wait = Math.Max(0, _nextErrorFlushTick - now);
                if (blockedUntil > now) wait = Math.Min(wait, blockedUntil - now);
                if (_unwritten.Count != 0) wait = Math.Min(wait, 1000);
                try
                {
                    await _wake.WaitAsync((int)Math.Min(int.MaxValue, wait), _stopping.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
            await FinalFlushAsync().ConfigureAwait(false);
        }

        private async Task FinalFlushAsync()
        {
            try
            {
                Collect(true);
                using (var deadline = new CancellationTokenSource(_policy.ShutdownFlushMilliseconds))
                {
                    await SendPendingAsync(deadline.Token).ConfigureAwait(false);
                }
            }
            catch
            {
            }
        }

        private async Task<bool> SendPendingAsync(CancellationToken cancellationToken)
        {
            _cachedInstallId ??= _installationId.TryLoadOrCreate();
            if (_cachedInstallId == null) return false;
            var batchLimit = _policy.MaxBatchEvents;
            while (true)
            {
                var batch = _queue.PeekBatch(batchLimit);
                if (batch.Count == 0) return true;
                var result = await _transport.SendBatchAsync(_cachedInstallId, batch, cancellationToken).ConfigureAwait(false);
                if (result == TelemetrySendResult.Retry) return false;
                if (result == TelemetrySendResult.PayloadTooLarge && batch.Count > 1)
                {
                    batchLimit = Math.Max(1, batch.Count / 2);
                    continue;
                }
                if (!_queue.RemoveById(batch.Select(item => item.EventId))) return false;
                batchLimit = _policy.MaxBatchEvents;
            }
        }

        private void Collect(bool flushErrors)
        {
            if (flushErrors || Environment.TickCount64 >= _nextErrorFlushTick) FlushErrors();
            while (_incoming.TryDequeue(out var item))
            {
                Interlocked.Decrement(ref _incomingCount);
                _unwritten.Add(item);
            }
            if (_unwritten.Count == 0) return;
            if (_queue.Append(_unwritten))
            {
                _unwritten.Clear();
            }
            else if (_unwritten.Count > _policy.MaxPendingEvents)
            {
                _unwritten.RemoveRange(0, _unwritten.Count - _policy.MaxPendingEvents);
            }
        }

        private void FlushErrors()
        {
            _nextErrorFlushTick = Environment.TickCount64 + _policy.ErrorFlushSeconds * 1000L;
            if (!_versionIsValid) return;
            for (var index = 0; index < _errorCounts.Length; index++)
            {
                var remaining = Interlocked.Exchange(ref _errorCounts[index], 0);
                var kind = TelemetryNames.Of((TelemetryErrorKind)index);
                while (remaining > 0)
                {
                    var count = Math.Min(remaining, MaxErrorCount);
                    remaining -= count;
                    _unwritten.Add(TelemetryEvent.Create("error", w =>
                    {
                        w.WriteString("app_version", _clientVersion);
                        w.WriteString("error_kind", kind);
                        w.WriteNumber("count", count);
                    }));
                }
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _stopping.Cancel();
            Wake();
            try
            {
                _worker.Wait(_policy.ShutdownFlushMilliseconds + 1000);
            }
            catch
            {
            }
            _ = _worker.ContinueWith(
                _ =>
                {
                    _transport.Dispose();
                    _stopping.Dispose();
                    _wake.Dispose();
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    internal static class TelemetryValues
    {
        public static bool IsVersion(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 48 || value[0] < '0' || value[0] > '9') return false;
            foreach (var ch in value)
            {
                var ok = ch >= '0' && ch <= '9' || ch >= 'a' && ch <= 'z' || ch >= 'A' && ch <= 'Z' ||
                         ch == '.' || ch == '+' || ch == '_' || ch == '-';
                if (!ok) return false;
            }
            return true;
        }

        public static bool IsLanguage(string value)
        {
            return value != null && value.Length == 5 &&
                   value[0] >= 'a' && value[0] <= 'z' && value[1] >= 'a' && value[1] <= 'z' && value[2] == '_' &&
                   value[3] >= 'A' && value[3] <= 'Z' && value[4] >= 'A' && value[4] <= 'Z';
        }
    }

    public sealed class TelemetryGameSettings
    {
        private readonly string _language;
        private readonly int _enabledFeatureCount;
        private readonly int _visibleItemCount;
        private readonly int _availableAlertCount;
        private readonly int _completionAlertCount;
        private readonly string _completionDisplayMode;
        private readonly int _completionCountdownSeconds;
        private readonly int _abilityDisplayModeCount;
        private readonly bool _showTransportCargo;

        public TelemetryGameSettings(
            string language,
            int enabledFeatureCount,
            int visibleItemCount,
            int availableAlertCount,
            int completionAlertCount,
            string completionDisplayMode,
            int completionCountdownSeconds,
            int abilityDisplayModeCount,
            bool showTransportCargo)
        {
            _language = language;
            _enabledFeatureCount = enabledFeatureCount;
            _visibleItemCount = visibleItemCount;
            _availableAlertCount = availableAlertCount;
            _completionAlertCount = completionAlertCount;
            _completionDisplayMode = completionDisplayMode;
            _completionCountdownSeconds = completionCountdownSeconds;
            _abilityDisplayModeCount = abilityDisplayModeCount;
            _showTransportCargo = showTransportCargo;
        }

        internal void Write(Utf8JsonWriter w)
        {
            w.WriteString("language", _language);
            w.WriteNumber("enabled_feature_count", Clamp(_enabledFeatureCount));
            w.WriteNumber("visible_item_count", Clamp(_visibleItemCount));
            w.WriteNumber("available_alert_count", Clamp(_availableAlertCount));
            w.WriteNumber("completion_alert_count", Clamp(_completionAlertCount));
            w.WriteString("completion_display_mode", _completionDisplayMode);
            w.WriteNumber("completion_countdown_seconds", Clamp(_completionCountdownSeconds));
            w.WriteNumber("ability_display_mode_count", Clamp(_abilityDisplayModeCount));
            w.WriteBoolean("show_transport_cargo", _showTransportCargo);
        }

        private static int Clamp(int value) => Math.Min(10000, Math.Max(0, value));
    }
}
