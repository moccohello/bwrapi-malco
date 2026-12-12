using Malco.Telemetry;

namespace Malco.Launcher;

internal sealed class UpdateReport(InstallRoot root) : IDisposable
{
    private TelemetryClient? _client;
    private bool _opened;

    public void Result(string from, string to, TelemetryUpdateResult result, bool required)
    {
        if (!_opened)
        {
            _opened = true;
            _client = TelemetryClient.TryCreateForInstallRoot(
                root.Root, typeof(UpdateReport).Assembly.GetName().Version?.ToString(3) ?? "");
        }
        _client?.TrackUpdateResult(from, to, result, required);
    }

    public void Dispose() => _client?.Dispose();
}
