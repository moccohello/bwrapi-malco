using System;
using System.Linq;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Malco.Telemetry.Tests
{
    public sealed class EventSerializationTests : IDisposable
    {
        private const string SessionId = "cccccccc-1111-4222-8333-666666666666";
        private readonly TestEnvironment _env = new TestEnvironment();

        public void Dispose() => _env.Dispose();

        private JsonElement[] Run(Action<TelemetryClient> track)
        {
            var handler = FakeHandler.Status(HttpStatusCode.Accepted);
            var client = _env.CreateClient(handler);
            track(client);
            client.Dispose();
            var events = handler.AllEvents.ToArray();
            foreach (var item in events) Contract.AssertValid(item);
            return events;
        }

        private static JsonElement Props(JsonElement item) => item.GetProperty("properties");

        [Fact]
        public void AppStartedCarriesVersionLanguageLauncherAndMode()
        {
            var events = Run(c =>
            {
                c.TrackAppStarted("ko_KR", true, TelemetryRunMode.Installed);
                c.TrackAppStarted("ko", true, TelemetryRunMode.Installed);
            });
            var item = Assert.Single(events);
            Assert.Equal("app_started", item.GetProperty("event_name").GetString());
            var p = Props(item);
            Assert.Equal("1.0.12", p.GetProperty("app_version").GetString());
            Assert.Equal("ko_KR", p.GetProperty("language").GetString());
            Assert.True(p.GetProperty("via_launcher").GetBoolean());
            Assert.Equal("installed", p.GetProperty("run_mode").GetString());
        }

        [Theory]
        [InlineData(0, "lt_1s")]
        [InlineData(999, "lt_1s")]
        [InlineData(1000, "1_3s")]
        [InlineData(2999, "1_3s")]
        [InlineData(3000, "3_10s")]
        [InlineData(9999, "3_10s")]
        [InlineData(10000, "10_30s")]
        [InlineData(29999, "10_30s")]
        [InlineData(30000, "ge_30s")]
        [InlineData(3600000, "ge_30s")]
        [InlineData(-500, "lt_1s")]
        public void AttachTimeIsBucketed(int milliseconds, string expected)
        {
            Assert.Equal(expected, TelemetryNames.AttachTime(TimeSpan.FromMilliseconds(milliseconds)));
        }

        [Fact]
        public void GameAttachedRejectsUnknownBits()
        {
            var events = Run(c =>
            {
                c.TrackGameAttached(TelemetryGameBits.X86, TimeSpan.FromSeconds(2));
                c.TrackGameAttached(TelemetryGameBits.Unknown, TimeSpan.FromSeconds(2));
            });
            var p = Props(Assert.Single(events));
            Assert.Equal("x86", p.GetProperty("game_bits").GetString());
            Assert.Equal("1_3s", p.GetProperty("attach_time").GetString());
        }

        [Fact]
        public void AttachFailedOmitsBuildFieldsForOtherCauses()
        {
            var events = Run(c =>
            {
                c.TrackAttachFailed(TelemetryGameBits.Unknown, TimeSpan.FromSeconds(40), TelemetryAttachFailure.Timeout);
            });
            var p = Props(Assert.Single(events));
            Assert.Equal("unknown", p.GetProperty("game_bits").GetString());
            Assert.Equal("ge_30s", p.GetProperty("attach_time").GetString());
            Assert.Equal("timeout", p.GetProperty("failure").GetString());
            Assert.False(p.TryGetProperty("image_size", out _));
            Assert.False(p.TryGetProperty("build_timestamp", out _));
        }

        [Fact]
        public void UnsupportedGameBuildCarriesLowercaseEightDigitHex()
        {
            var events = Run(c => c.TrackUnsupportedGameBuild(TelemetryGameBits.X64, TimeSpan.FromMilliseconds(500), 0x1A2Bu, 0xABCDEF01u));
            var p = Props(Assert.Single(events));
            Assert.Equal("unsupported_game_build", p.GetProperty("failure").GetString());
            Assert.Equal("00001a2b", p.GetProperty("image_size").GetString());
            Assert.Equal("abcdef01", p.GetProperty("build_timestamp").GetString());
            Assert.Equal("lt_1s", p.GetProperty("attach_time").GetString());
        }

        private static TelemetryGameSettings Settings() =>
            new TelemetryGameSettings("ko_KR", 7, 50, 3, 2, "progress", 10, 1, true);

        [Fact]
        public void GameStartedAddsMatchKindAndSortedDistinctFeatures()
        {
            var events = Run(c => c.TrackGameStarted(
                SessionId,
                "zerg",
                Settings(),
                TelemetryMatchKind.Replay,
                new[] { TelemetryFeature.Units, TelemetryFeature.Workers, TelemetryFeature.Units, TelemetryFeature.TargetHighlight, (TelemetryFeature)999 }));
            var p = Props(Assert.Single(events));
            Assert.Equal("replay", p.GetProperty("match_kind").GetString());
            Assert.Equal(new[] { "target-highlight", "units", "workers" },
                p.GetProperty("enabled_features").EnumerateArray().Select(e => e.GetString()).ToArray());
        }

        [Fact]
        public void GameStartedRejectsBadIdentityAndRace()
        {
            var events = Run(c =>
            {
                c.TrackGameStarted("not-a-uuid", "terran", Settings(), TelemetryMatchKind.Replay, null);
                c.TrackGameStarted(SessionId, "random", Settings(), TelemetryMatchKind.Replay, null);
                c.TrackGameStarted(SessionId, "protoss", null, TelemetryMatchKind.Replay, null);
            });
            Assert.Empty(events);
        }

        [Theory]
        [InlineData(0.0, 0)]
        [InlineData(1.5, 1)]
        [InlineData(61.0, 61)]
        [InlineData(999999.0, 86400)]
        [InlineData(-30.0, 0)]
        public void GameEndedClampsDuration(double seconds, int expectedSeconds)
        {
            var events = Run(c => c.TrackGameEnded(SessionId, TimeSpan.FromSeconds(seconds)));
            var p = Props(Assert.Single(events));
            Assert.Equal(SessionId, p.GetProperty("game_session_id").GetString());
            Assert.Equal(expectedSeconds, p.GetProperty("duration_seconds").GetInt32());
        }

        [Fact]
        public void ErrorsAreCountedPerKindAndSentOnceAtClose()
        {
            var events = Run(c =>
            {
                for (var i = 0; i < 3; i++) c.TrackError(TelemetryErrorKind.RenderFailed);
                c.TrackError(TelemetryErrorKind.Other);
                c.TrackError((TelemetryErrorKind)99);
            });
            Assert.Equal(2, events.Length);
            var counts = events.ToDictionary(e => Props(e).GetProperty("error_kind").GetString(), e => Props(e).GetProperty("count").GetInt32());
            Assert.Equal(3, counts["render_failed"]);
            Assert.Equal(1, counts["other"]);
        }

        [Fact]
        public void ErrorsAreSentAtTheFlushInterval()
        {
            _env.Policy.ErrorFlushSeconds = 1;
            var handler = FakeHandler.Status(HttpStatusCode.Accepted);
            using (var client = _env.CreateClient(handler))
            {
                client.TrackError(TelemetryErrorKind.AbiMismatch);
                client.TrackError(TelemetryErrorKind.AbiMismatch);
                Assert.True(Wait.Until(() => handler.EventsNamed("error").Any()));
                Assert.Equal(2, Props(handler.EventsNamed("error").First()).GetProperty("count").GetInt32());
            }
        }

        [Fact]
        public void UpdateResultCarriesVersionsResultAndRequiredFlag()
        {
            var events = Run(c =>
            {
                c.TrackUpdateResult("1.0.11", "1.0.12", TelemetryUpdateResult.RolledBack, true);
                c.TrackUpdateResult("", "1.0.12", TelemetryUpdateResult.Success, false);
                c.TrackUpdateResult("1.0.11", "C:\\Users\\x", TelemetryUpdateResult.Success, false);
            });
            var p = Props(Assert.Single(events));
            Assert.Equal("1.0.11", p.GetProperty("from_version").GetString());
            Assert.Equal("1.0.12", p.GetProperty("to_version").GetString());
            Assert.Equal("rolled_back", p.GetProperty("result").GetString());
            Assert.True(p.GetProperty("required").GetBoolean());
        }

        [Fact]
        public void EventsAreSkippedWhenTheClientVersionIsNotAVersion()
        {
            var handler = FakeHandler.Status(HttpStatusCode.Accepted);
            var client = _env.CreateClient(handler, "not a version");
            client.TrackAppStarted("ko_KR", false, TelemetryRunMode.Development);
            client.TrackError(TelemetryErrorKind.Other);
            client.TrackUpdateResult("1.0.1", "1.0.2", TelemetryUpdateResult.Cancelled, false);
            client.Dispose();
            Assert.Equal("update_result", Assert.Single(handler.AllEvents).GetProperty("event_name").GetString());
        }

        [Fact]
        public void BatchesNeverExceedThirtyTwoEvents()
        {
            var handler = FakeHandler.Status(HttpStatusCode.Accepted);
            var client = _env.CreateClient(handler);
            for (var i = 0; i < 50; i++) client.TrackGameEnded(SessionId, TimeSpan.FromSeconds(i));
            client.Dispose();
            Assert.Equal(50, handler.AllEvents.Count());
            Assert.All(handler.Requests, r =>
            {
                Assert.InRange(r.Events.Count, 1, 32);
                Assert.Equal(1, r.SchemaVersion);
                Assert.Matches("^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$", r.InstallId);
            });
        }
    }
}
