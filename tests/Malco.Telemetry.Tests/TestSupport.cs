using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Malco.Telemetry.Tests
{
    internal sealed class TestEnvironment : IDisposable
    {
        public TestEnvironment()
        {
            Root = Path.Combine(AppContext.BaseDirectory, "work", Guid.NewGuid().ToString("N"));
            DataDirectory = Path.Combine(Root, "data");
            Directory.CreateDirectory(DataDirectory);
            Policy = new TelemetryPolicy
            {
                QueueMutexName = "Local\\Malco.Telemetry.Tests." + Guid.NewGuid().ToString("N"),
                RetryMinSeconds = 1,
                RetryMaxSeconds = 2,
                MutexWaitMilliseconds = 2000,
                ErrorFlushSeconds = 3600
            };
        }

        public string Root { get; }
        public string DataDirectory { get; }
        public TelemetryPolicy Policy { get; }
        public string QueuePath => Path.Combine(DataDirectory, Policy.QueueFileName);
        public string IdPath => Path.Combine(DataDirectory, Policy.InstallationIdFileName);

        public TelemetryClient CreateClient(HttpMessageHandler handler, string version = "1.0.12")
            => new TelemetryClient(Policy, DataDirectory, version, handler);

        public AtomicTelemetryQueue CreateQueue() => new AtomicTelemetryQueue(QueuePath, Policy);

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch { }
        }
    }

    internal sealed class RecordedRequest
    {
        public string InstallId { get; set; }
        public int SchemaVersion { get; set; }
        public List<JsonElement> Events { get; } = new List<JsonElement>();
    }

    internal sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<int, RecordedRequest, HttpResponseMessage> _respond;
        private readonly object _sync = new object();
        private readonly List<RecordedRequest> _requests = new List<RecordedRequest>();

        public FakeHandler(Func<int, RecordedRequest, HttpResponseMessage> respond) { _respond = respond; }

        public static FakeHandler Status(HttpStatusCode code) => new FakeHandler((n, r) => new HttpResponseMessage(code));

        public IReadOnlyList<RecordedRequest> Requests { get { lock (_sync) return _requests.ToArray(); } }

        public IEnumerable<JsonElement> AllEvents => Requests.SelectMany(r => r.Events);

        public IEnumerable<JsonElement> EventsNamed(string name)
            => AllEvents.Where(e => e.GetProperty("event_name").GetString() == name);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var recorded = new RecordedRequest();
            var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            recorded.SchemaVersion = root.GetProperty("schema_version").GetInt32();
            recorded.InstallId = root.GetProperty("install_id").GetString();
            foreach (var item in root.GetProperty("events").EnumerateArray()) recorded.Events.Add(item);
            int number;
            lock (_sync)
            {
                _requests.Add(recorded);
                number = _requests.Count;
            }
            return _respond(number, recorded);
        }
    }

    internal static class Wait
    {
        public static bool Until(Func<bool> condition, int timeoutMs = 15000)
        {
            var deadline = Environment.TickCount64 + timeoutMs;
            while (Environment.TickCount64 < deadline)
            {
                if (condition()) return true;
                Thread.Sleep(20);
            }
            return condition();
        }
    }

    internal static class Contract
    {
        private static readonly Dictionary<string, (string[] Required, string[] Optional)> Specs = new Dictionary<string, (string[], string[])>
        {
            ["app_started"] = (new[] { "app_version", "language", "via_launcher", "run_mode" }, new string[0]),
            ["game_attached"] = (new[] { "app_version", "game_bits", "attach_time" }, new string[0]),
            ["attach_failed"] = (new[] { "app_version", "game_bits", "attach_time", "failure" }, new[] { "image_size", "build_timestamp" }),
            ["game_started"] = (new[] { "game_session_id", "race", "app_version", "settings" }, new[] { "match_kind", "enabled_features" }),
            ["game_ended"] = (new[] { "game_session_id", "duration_seconds" }, new string[0]),
            ["error"] = (new[] { "app_version", "error_kind", "count" }, new string[0]),
            ["update_result"] = (new[] { "from_version", "to_version", "result", "required" }, new string[0])
        };

        public static void AssertValid(JsonElement item)
        {
            var keys = item.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
            Xunit.Assert.Equal(new[] { "event_id", "event_name", "occurred_at_utc", "properties" }, keys);
            Xunit.Assert.Matches("^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[0-9a-f]{4}-[0-9a-f]{12}$", item.GetProperty("event_id").GetString());
            Xunit.Assert.True(DateTimeOffset.TryParse(item.GetProperty("occurred_at_utc").GetString(), out _));
            var spec = Specs[item.GetProperty("event_name").GetString()];
            var names = item.GetProperty("properties").EnumerateObject().Select(p => p.Name).ToArray();
            foreach (var required in spec.Required) Xunit.Assert.Contains(required, names);
            foreach (var name in names) Xunit.Assert.Contains(name, spec.Required.Concat(spec.Optional));
        }
    }
}
