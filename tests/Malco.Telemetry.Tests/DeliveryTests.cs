using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Malco.Telemetry.Tests
{
    public sealed class DeliveryTests : IDisposable
    {
        private const string SessionId = "cccccccc-1111-4222-8333-666666666666";
        private readonly TestEnvironment _env = new TestEnvironment();

        public void Dispose() => _env.Dispose();

        [Theory]
        [InlineData(HttpStatusCode.Accepted)]
        [InlineData(HttpStatusCode.BadRequest)]
        public void AcceptedAndRejectedBatchesAreRemoved(HttpStatusCode status)
        {
            var handler = new FakeHandler((n, r) => new HttpResponseMessage(status)
            {
                Content = new StringContent("{\"accepted\":1,\"duplicates\":0,\"rejected\":1,\"rejections\":[{\"index\":1}]}")
            });
            using (var client = _env.CreateClient(handler))
            {
                client.TrackGameEnded(SessionId, TimeSpan.FromSeconds(5));
                client.TrackGameEnded(SessionId, TimeSpan.FromSeconds(6));
                Assert.True(Wait.Until(() => handler.AllEvents.Count() >= 2));
                Assert.True(Wait.Until(() => !File.Exists(_env.QueuePath)));
            }
            Assert.Equal(2, handler.AllEvents.Count());
        }

        [Theory]
        [InlineData(HttpStatusCode.InternalServerError)]
        [InlineData(HttpStatusCode.ServiceUnavailable)]
        [InlineData(HttpStatusCode.TooManyRequests)]
        public void ServerFailuresKeepEventsAndTheyAreSentAgain(HttpStatusCode failure)
        {
            var handler = new FakeHandler((n, r) => new HttpResponseMessage(n == 1 ? failure : HttpStatusCode.Accepted));
            using (var client = _env.CreateClient(handler))
            {
                client.TrackGameEnded(SessionId, TimeSpan.FromSeconds(5));
                Assert.True(Wait.Until(() => handler.Requests.Count >= 1));
                Assert.True(File.Exists(_env.QueuePath));
                Assert.True(Wait.Until(() => handler.Requests.Count >= 2));
                Assert.True(Wait.Until(() => !File.Exists(_env.QueuePath)));
            }
            var ids = handler.Requests.Select(r => r.Events.Single().GetProperty("event_id").GetString()).Distinct();
            Assert.Single(ids);
        }

        [Fact]
        public void NetworkErrorsKeepEventsInTheQueueFile()
        {
            var handler = new ThrowingHandler();
            var client = _env.CreateClient(handler);
            client.TrackGameEnded(SessionId, TimeSpan.FromSeconds(5));
            client.TrackError(TelemetryErrorKind.RenderFailed);
            client.Dispose();
            var content = File.ReadAllText(_env.QueuePath);
            Assert.Contains("game_ended", content);
            Assert.Contains("render_failed", content);
        }

        [Fact]
        public void PayloadTooLargeSplitsTheBatchUntilEverythingIsDelivered()
        {
            var handler = new FakeHandler((n, r) => new HttpResponseMessage(r.Events.Count > 1 ? HttpStatusCode.RequestEntityTooLarge : HttpStatusCode.Accepted));
            var client = _env.CreateClient(handler);
            for (var i = 0; i < 3; i++) client.TrackGameEnded(SessionId, TimeSpan.FromSeconds(i));
            client.Dispose();
            var delivered = handler.Requests.Where(r => r.Events.Count == 1).Select(r => r.Events[0].GetProperty("event_id").GetString()).Distinct();
            Assert.Equal(3, delivered.Count());
            Assert.False(File.Exists(_env.QueuePath));
        }

        [Fact]
        public void TrackReturnsImmediatelyWhileTheNetworkIsStuck()
        {
            var handler = new StuckHandler();
            var client = _env.CreateClient(handler);
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < 60; i++) client.TrackGameEnded(SessionId, TimeSpan.FromSeconds(i));
            watch.Stop();
            Assert.True(watch.ElapsedMilliseconds < 1000, "Track took " + watch.ElapsedMilliseconds + " ms");
            Assert.True(Wait.Until(() => handler.Started));

            watch.Restart();
            client.Dispose();
            Assert.True(watch.ElapsedMilliseconds < _env.Policy.ShutdownFlushMilliseconds + 1500, "Dispose took " + watch.ElapsedMilliseconds + " ms");
            Assert.Equal(60, File.ReadAllText(_env.QueuePath).Split("game_ended").Length - 1);
        }

        [Fact]
        public void DisposeSendsPendingEventsOnceBeforeReturning()
        {
            var handler = FakeHandler.Status(HttpStatusCode.Accepted);
            var client = _env.CreateClient(handler);
            client.TrackAppStarted("ko_KR", true, TelemetryRunMode.Installed);
            client.TrackError(TelemetryErrorKind.UnhandledException);
            client.Dispose();
            Assert.Equal(new[] { "app_started", "error" }, handler.AllEvents.Select(e => e.GetProperty("event_name").GetString()).OrderBy(n => n).ToArray());
            Assert.False(File.Exists(_env.QueuePath));
        }

        [Fact]
        public void TrackAfterDisposeIsIgnored()
        {
            var handler = FakeHandler.Status(HttpStatusCode.Accepted);
            var client = _env.CreateClient(handler);
            client.Dispose();
            client.TrackAppStarted("ko_KR", true, TelemetryRunMode.Installed);
            client.TrackError(TelemetryErrorKind.Other);
            client.Dispose();
            Assert.Empty(handler.Requests);
        }

        private sealed class ThrowingHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => throw new HttpRequestException("offline");
        }

        private sealed class StuckHandler : HttpMessageHandler
        {
            private int _started;
            public bool Started => Volatile.Read(ref _started) != 0;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Interlocked.Exchange(ref _started, 1);
                await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
                return null;
            }
        }
    }
}
