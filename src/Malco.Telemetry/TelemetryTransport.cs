using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Malco.Telemetry
{
    internal sealed class TelemetryTransport : IDisposable
    {
        private readonly TelemetryPolicy _policy;
        private readonly HttpClient _http;

        public TelemetryTransport(TelemetryPolicy policy, HttpMessageHandler handler = null)
        {
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false })
            {
                Timeout = TimeSpan.FromSeconds(policy.RequestTimeoutSeconds)
            };
        }

        public async Task<TelemetrySendResult> SendBatchAsync(
            string installId,
            IReadOnlyList<TelemetryEvent> events,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(installId) || events == null || events.Count == 0)
                return TelemetrySendResult.Accepted;

            using var request = new HttpRequestMessage(HttpMethod.Post, _policy.EventBatchUri)
            {
                Content = new ByteArrayContent(BuildBody(installId, events))
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json")
            {
                CharSet = "utf-8"
            };
            using var response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            return Classify(response.StatusCode);
        }

        internal static byte[] BuildBody(string installId, IReadOnlyList<TelemetryEvent> events)
        {
            using (var stream = new MemoryStream())
            {
                Write(stream, "{\"schema_version\":1,\"install_id\":\"" + installId + "\",\"events\":[");
                for (var i = 0; i < events.Count; i++)
                {
                    if (i != 0) stream.WriteByte((byte)',');
                    stream.Write(events[i].Json, 0, events[i].Json.Length);
                }
                Write(stream, "]}");
                return stream.ToArray();
            }
        }

        internal static TelemetrySendResult Classify(HttpStatusCode status)
        {
            if (status == HttpStatusCode.Accepted) return TelemetrySendResult.Accepted;
            if (status == HttpStatusCode.RequestEntityTooLarge) return TelemetrySendResult.PayloadTooLarge;
            if (status == HttpStatusCode.RequestTimeout || status == HttpStatusCode.TooManyRequests) return TelemetrySendResult.Retry;
            if ((int)status >= 400 && (int)status < 500) return TelemetrySendResult.PermanentFailure;
            return TelemetrySendResult.Retry;
        }

        private static void Write(Stream stream, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        public void Dispose() => _http.Dispose();
    }

    internal enum TelemetrySendResult
    {
        Accepted,
        PermanentFailure,
        PayloadTooLarge,
        Retry
    }
}
