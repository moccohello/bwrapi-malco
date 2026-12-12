using System;
using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Malco.Telemetry
{
    internal sealed class TelemetryEvent
    {
        private TelemetryEvent(string eventId, byte[] json)
        {
            EventId = eventId;
            Json = json;
        }

        public string EventId { get; }

        public byte[] Json { get; }

        internal static TelemetryEvent Create(string eventName, Action<Utf8JsonWriter> writeProperties)
        {
            var eventId = Guid.NewGuid().ToString("D");
            var buffer = new ArrayBufferWriter<byte>(256);
            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                writer.WriteString("event_id", eventId);
                writer.WriteString("event_name", eventName);
                writer.WriteString("occurred_at_utc", DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
                writer.WriteStartObject("properties");
                writeProperties(writer);
                writer.WriteEndObject();
                writer.WriteEndObject();
            }
            return new TelemetryEvent(eventId, buffer.WrittenSpan.ToArray());
        }

        internal static bool TryFromElement(JsonElement element, out TelemetryEvent item)
        {
            item = null;
            if (element.ValueKind != JsonValueKind.Object ||
                !element.TryGetProperty("event_id", out var id) ||
                id.ValueKind != JsonValueKind.String) return false;
            var eventId = id.GetString();
            if (string.IsNullOrEmpty(eventId)) return false;
            item = new TelemetryEvent(eventId, Encoding.UTF8.GetBytes(element.GetRawText()));
            return true;
        }
    }
}
