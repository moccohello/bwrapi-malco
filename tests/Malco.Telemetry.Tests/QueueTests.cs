using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Malco.Telemetry.Tests
{
    public sealed class QueueTests : IDisposable
    {
        private readonly TestEnvironment _env = new TestEnvironment();

        public void Dispose() => _env.Dispose();

        private static TelemetryEvent Item(int number) =>
            TelemetryEvent.Create("game_ended", w =>
            {
                w.WriteString("game_session_id", "cccccccc-1111-4222-8333-666666666666");
                w.WriteNumber("duration_seconds", number);
            });

        private static string[] Ids(System.Collections.Generic.IEnumerable<TelemetryEvent> events) =>
            events.Select(e => e.EventId).ToArray();

        [Fact]
        public void OverflowByCountDropsTheOldestEvents()
        {
            _env.Policy.MaxPendingEvents = 5;
            _env.Policy.MaxBatchEvents = 5;
            var queue = _env.CreateQueue();
            var all = Enumerable.Range(0, 8).Select(Item).ToArray();
            Assert.True(queue.Append(all.Take(3)));
            Assert.True(queue.Append(all.Skip(3)));
            Assert.Equal(Ids(all.Skip(3)), Ids(queue.PeekBatch(10)));
        }

        [Fact]
        public void OverflowByBytesDropsTheOldestEvents()
        {
            var all = Enumerable.Range(0, 6).Select(Item).ToArray();
            var oneEvent = all[0].Json.Length;
            _env.Policy.MaxQueueBytes = 2 + 3 * oneEvent + 2;
            _env.Policy.MaxEventBytes = oneEvent + 16;
            var queue = _env.CreateQueue();
            Assert.True(queue.Append(all));
            Assert.Equal(Ids(all.Skip(3)), Ids(queue.PeekBatch(10)));
            Assert.True(new FileInfo(_env.QueuePath).Length <= _env.Policy.MaxQueueBytes);
        }

        [Fact]
        public void EventsLargerThanTheEventLimitAreNotStored()
        {
            _env.Policy.MaxEventBytes = 300;
            var queue = _env.CreateQueue();
            var small = Item(1);
            var big = TelemetryEvent.Create("error", w => w.WriteString("error_kind", new string((char)120, 500)));
            Assert.True(queue.Append(new[] { big, small }));
            Assert.Equal(new[] { small.EventId }, Ids(queue.PeekBatch(10)));
        }

        [Fact]
        public void QueueFileIsAJsonArrayOfTheStoredEvents()
        {
            var queue = _env.CreateQueue();
            var item = Item(7);
            queue.Append(new[] { item });
            using (var document = JsonDocument.Parse(File.ReadAllBytes(_env.QueuePath)))
            {
                var element = Assert.Single(document.RootElement.EnumerateArray());
                Assert.Equal(item.EventId, element.GetProperty("event_id").GetString());
                Assert.Equal(7, element.GetProperty("properties").GetProperty("duration_seconds").GetInt32());
            }
        }
    }
}
