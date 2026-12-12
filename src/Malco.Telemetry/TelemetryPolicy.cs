using System;

namespace Malco.Telemetry
{
    internal sealed class TelemetryPolicy
    {
        internal const string ServiceUrlVariable = "MALCO_TELEMETRY_URL";
        private const string DefaultServiceUrl = "https://api.horangmalco.com/";
        private const string EventBatchPath = "/api/v1/events/batch";

        public Uri EventBatchUri { get; set; } = ResolveEventBatchUri();
        public string InstallationIdFileName { get; set; } = "telemetry-installation-id.txt";
        public string QueueFileName { get; set; } = "telemetry-queue.json";
        public string QueueMutexName { get; set; } = @"Local\Malco.Telemetry.Queue.v1";
        public int MaxPendingEvents { get; set; } = 256;
        public int MaxQueueBytes { get; set; } = 1048576;
        public int MaxEventBytes { get; set; } = 8192;
        public int MaxBatchEvents { get; set; } = 32;
        public int MaxInMemoryEvents { get; set; } = 64;
        public int RequestTimeoutSeconds { get; set; } = 5;
        public int RetryMinSeconds { get; set; } = 15;
        public int RetryMaxSeconds { get; set; } = 3600;
        public int MutexWaitMilliseconds { get; set; } = 250;
        public int ErrorFlushSeconds { get; set; } = 600;
        public int ShutdownFlushMilliseconds { get; set; } = 2000;

        private static Uri ResolveEventBatchUri()
        {
            var value = Environment.GetEnvironmentVariable(ServiceUrlVariable);
            var baseUri = Uri.TryCreate(value, UriKind.Absolute, out var custom) ? custom : new Uri(DefaultServiceUrl);
            return new Uri(baseUri, EventBatchPath);
        }
    }
}
