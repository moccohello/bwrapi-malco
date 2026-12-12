using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Malco.Diagnostics;
using Malco.Link;
using Malco.Models;
using Malco.Scene;
using Malco.Telemetry;

namespace Malco.Integration.Telemetry
{
    internal sealed class MalcoTelemetryIntegration : IDisposable
    {
        private static readonly Regex UnsupportedBuild = new Regex(
            @"image size 0x(?<size>[0-9a-fA-F]{1,8}), build time 0x(?<time>[0-9a-fA-F]{1,8})",
            RegexOptions.CultureInvariant);

        private readonly TelemetryClient _client;
        private string _lastFailure;
        private string _sessionId;
        private long _startedAt;
        private bool _pendingStart;
        private bool _startSent;
        private bool _failed;

        public MalcoTelemetryIntegration(TelemetryClient client)
        {
            _client = client;
        }

        public static MalcoTelemetryIntegration Create(string version)
        {
            var enabled = AppPaths.IsInstalled ||
                          !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MALCO_TELEMETRY_URL"));
            return new MalcoTelemetryIntegration(
                enabled ? TelemetryClient.TryCreate(AppPaths.UserDataDirectory, version) : null);
        }

        public void AppStarted(string language, bool viaLauncher)
        {
            Guarded(() => _client.TrackAppStarted(
                language, viaLauncher, AppPaths.IsInstalled ? TelemetryRunMode.Installed : TelemetryRunMode.Development));
        }

        public void Attached(uint bits, TimeSpan elapsed)
        {
            _lastFailure = null;
            Guarded(() => _client.TrackGameAttached(Bits(bits), elapsed));
        }

        public void AttachFailed(uint pid, uint bits, TimeSpan elapsed, FailureReason reason, string message)
        {
            var key = pid.ToString(CultureInfo.InvariantCulture) + ":" + reason;
            if (key == _lastFailure) return;
            _lastFailure = key;
            Guarded(() =>
            {
                var gameBits = Bits(bits);
                if (reason == FailureReason.UnsupportedGame && TryParseBuild(message, out var size, out var timestamp))
                {
                    _client.TrackUnsupportedGameBuild(gameBits, elapsed, size, timestamp);
                    return;
                }

                _client.TrackAttachFailed(gameBits, elapsed, Failure(reason));
            });
        }

        public bool StartPending => _pendingStart && _client != null;

        public void MatchBegan()
        {
            _sessionId = Guid.NewGuid().ToString("D");
            _startedAt = Stopwatch.GetTimestamp();
            _pendingStart = true;
            _startSent = false;
        }

        public void MatchReading(SceneSettings settings, MatchKind kind, Race race)
        {
            if (!_pendingStart) return;
            _pendingStart = false;
            Guarded(() =>
            {
                var layout = settings.Layout;
                var features = EnabledFeatures(settings);
                _client.TrackGameStarted(
                    _sessionId,
                    RaceName(race),
                    new TelemetryGameSettings(
                        layout.Language,
                        features.Count,
                        layout.ItemSettings.Count(entry => entry.Value.Show),
                        layout.ItemSettings.Count(entry => entry.Value.AvailableAlert),
                        layout.ItemSettings.Count(entry => entry.Value.CompletionAlert),
                        settings.Preferences.ShowsWholeProgress ? "progress" : "countdown_10s",
                        layout.CompletionCountdownSeconds,
                        layout.AbilityDisplayModes.Count,
                        layout.ShowTransportCargo),
                    kind == MatchKind.Replay ? TelemetryMatchKind.Replay
                        : kind == MatchKind.Observer ? TelemetryMatchKind.Observer
                        : TelemetryMatchKind.Game,
                    features);
                _startSent = true;
            });
        }

        public void MatchEnded()
        {
            var id = _sessionId;
            var sent = _startSent;
            _sessionId = null;
            _pendingStart = false;
            _startSent = false;
            if (id == null || !sent) return;
            var duration = TimeSpan.FromSeconds((Stopwatch.GetTimestamp() - _startedAt) / (double)Stopwatch.Frequency);
            Guarded(() => _client.TrackGameEnded(id, duration));
        }

        public void Error(TelemetryErrorKind kind) => Guarded(() => _client.TrackError(kind));

        public void Dispose()
        {
            try { _client?.Dispose(); }
            catch (Exception error) { AppLog.Warn("telemetry could not close: " + error); }
        }

        private void Guarded(Action action)
        {
            if (_client == null) return;
            try { action(); }
            catch (Exception error)
            {
                if (_failed) return;
                _failed = true;
                AppLog.Warn("telemetry failed: " + error);
            }
        }

        private static TelemetryGameBits Bits(uint bits) =>
            bits == 64 ? TelemetryGameBits.X64 : bits == 32 ? TelemetryGameBits.X86 : TelemetryGameBits.Unknown;

        private static TelemetryAttachFailure Failure(FailureReason reason)
        {
            switch (reason)
            {
                case FailureReason.PrivilegeMismatch: return TelemetryAttachFailure.ElevationMismatch;
                case FailureReason.OtherBuildDll: return TelemetryAttachFailure.ForeignDllPresent;
                case FailureReason.InjectionFailed: return TelemetryAttachFailure.InjectionFailed;
                case FailureReason.TimedOut: return TelemetryAttachFailure.Timeout;
                default: return TelemetryAttachFailure.Other;
            }
        }

        internal static bool TryParseBuild(string message, out uint size, out uint timestamp)
        {
            size = 0;
            timestamp = 0;
            var match = message == null ? null : UnsupportedBuild.Match(message);
            return match != null && match.Success &&
                   uint.TryParse(match.Groups["size"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out size) &&
                   uint.TryParse(match.Groups["time"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out timestamp);
        }

        // The server accepts only the three races; a replay or observer view has none.
        private static string RaceName(Race race)
        {
            switch (race)
            {
                case Race.Zerg: return "zerg";
                case Race.Protoss: return "protoss";
                default: return "terran";
            }
        }

        private static List<TelemetryFeature> EnabledFeatures(SceneSettings settings)
        {
            var features = new List<TelemetryFeature>();
            if (!settings.HudVisible) return features;
            Add(features, settings, HudWidgetRegistry.Workers, TelemetryFeature.Workers);
            Add(features, settings, HudWidgetRegistry.Units, TelemetryFeature.Units);
            Add(features, settings, HudWidgetRegistry.Buildings, TelemetryFeature.Buildings);
            Add(features, settings, HudWidgetRegistry.Upgrades, TelemetryFeature.Upgrades);
            Add(features, settings, HudWidgetRegistry.AvailableUpgrades, TelemetryFeature.AvailableUpgrades);
            Add(features, settings, HudWidgetRegistry.UpgradeCompletionWarnings, TelemetryFeature.UpgradeCompletionWarnings);
            Add(features, settings, HudWidgetRegistry.BuildingRallyLines, TelemetryFeature.BuildingRallyLines);
            Add(features, settings, HudWidgetRegistry.UnitCommandLines, TelemetryFeature.UnitCommandLines);
            Add(features, settings, HudWidgetRegistry.MineralWorkers, TelemetryFeature.MineralWorkers);
            Add(features, settings, HudWidgetRegistry.GasWorkers, TelemetryFeature.GasWorkers);
            Add(features, settings, HudWidgetRegistry.TargetHighlight, TelemetryFeature.TargetHighlight);
            var layout = settings.Layout;
            if (settings.Preferences.AbilitiesInSelection) features.Add(TelemetryFeature.SelectionAbility);
            if (layout.ShowTransportCargo) features.Add(TelemetryFeature.TransportCargo);
            if (layout.ShowLarvaCountdown) features.Add(TelemetryFeature.LarvaCountdown);
            if (layout.ShowMorphTargetIcons) features.Add(TelemetryFeature.MorphTargetIcons);
            if (layout.ShowSpellTimers) features.Add(TelemetryFeature.SpellTimers);
            if (layout.ShowBurrowedUnits) features.Add(TelemetryFeature.BurrowedUnitIcons);
            return features;
        }

        private static void Add(List<TelemetryFeature> features, SceneSettings settings, string key, TelemetryFeature feature)
        {
            if (settings.IsEnabled(key)) features.Add(feature);
        }
    }
}
