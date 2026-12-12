using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Malco.Launcher.Tests;

internal sealed class TempRoot : IDisposable
{
    public TempRoot()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "malco-launcher-tests", Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Path);
        Install = new InstallRoot(System.IO.Path.Combine(Path, "Malco"));
        Directory.CreateDirectory(Install.Versions);
        Directory.CreateDirectory(Install.StateDirectory);
    }

    public string Path { get; }
    public InstallRoot Install { get; }

    public InstalledRelease AddRelease(string version, long sequence)
    {
        var directory = System.IO.Path.Combine(Install.Versions, version);
        Directory.CreateDirectory(directory);
        File.WriteAllText(System.IO.Path.Combine(directory, "Malco.exe"), version);
        StateStore.WriteMarker(directory, version, sequence);
        return new InstalledRelease { Version = version, Sequence = sequence, Path = "versions/" + version };
    }

    public void Dispose()
    {
        try { Directory.Delete(Path, true); }
        catch (IOException) { }
    }
}

internal sealed class FeedSigner : IDisposable
{
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public byte[] PublicKey => _key.ExportSubjectPublicKeyInfo();

    public byte[] Sign(object feed) => Sign(JsonSerializer.SerializeToUtf8Bytes(feed));

    public byte[] Sign(byte[] signed) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        signed = Convert.ToBase64String(signed),
        signature = Convert.ToBase64String(_key.SignData(signed, HashAlgorithmName.SHA256))
    });

    public static object Feed(long sequence, string version, long required, string url, byte[] archive, params object[] notes) => new
    {
        sequence,
        version,
        required_sequence = required,
        archive = new { url, length = archive.Length, sha256 = Convert.ToHexStringLower(SHA256.HashData(archive)) },
        notes,
        future_field = new { anything = true }
    };

    public static object Note(long sequence, string version) => new
    {
        sequence,
        version,
        date = "2000-01-01",
        ko = new[] { "• 변경 " + version },
        en = new[] { "• Change " + version }
    };

    public void Dispose() => _key.Dispose();
}

internal static class Zip
{
    public static byte[] Create(params (string Name, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name, CompressionLevel.NoCompression).Open());
                writer.Write(content);
            }
        }
        return stream.ToArray();
    }
}

internal sealed class TestServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Dictionary<string, Func<NetworkStream, Task>> _routes = [];
    private readonly CancellationTokenSource _stop = new();

    public TestServer()
    {
        _listener.Start();
        _ = AcceptLoop();
    }

    public string Url(string path) => "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port + path;

    public void Serve(string path, byte[] body) => _routes[path] = stream => Write(stream, "200 OK", body, "");

    public void Redirect(string path, string target) =>
        _routes[path] = stream => Write(stream, "302 Found", [], "Location: " + target + "\r\n");

    public void Stall(string path, byte[] body) => _routes[path] = async stream =>
    {
        var header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header);
        await stream.WriteAsync(body.AsMemory(0, body.Length / 2));
        await Task.Delay(Timeout.Infinite, _stop.Token);
    };

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
    }

    private async Task AcceptLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_stop.Token); }
            catch (Exception) { return; }
            _ = Task.Run(async () =>
            {
                using (client)
                {
                    var stream = client.GetStream();
                    var request = new StringBuilder();
                    var buffer = new byte[4096];
                    while (!request.ToString().Contains("\r\n\r\n"))
                    {
                        var read = await stream.ReadAsync(buffer);
                        if (read == 0) return;
                        request.Append(Encoding.ASCII.GetString(buffer, 0, read));
                    }
                    var path = request.ToString().Split(' ')[1];
                    try
                    {
                        if (_routes.TryGetValue(path, out var route)) await route(stream);
                        else await Write(stream, "404 Not Found", [], "");
                    }
                    catch (Exception) { }
                }
            });
        }
    }

    private static async Task Write(NetworkStream stream, string status, byte[] body, string headers)
    {
        var header = Encoding.ASCII.GetBytes(
            "HTTP/1.1 " + status + "\r\nContent-Length: " + body.Length + "\r\n" + headers + "Connection: close\r\n\r\n");
        await stream.WriteAsync(header);
        await stream.WriteAsync(body);
    }
}

internal sealed class FakeRunner(params int?[] results) : IMalcoRunner
{
    private int _next;
    public List<(string Directory, TimeSpan Watch)> Starts { get; } = [];

    public int? Start(string releaseDirectory, TimeSpan watch)
    {
        Starts.Add((releaseDirectory, watch));
        return _next < results.Length ? results[_next++] : null;
    }
}
