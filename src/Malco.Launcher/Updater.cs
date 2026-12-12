using System.IO.Compression;
using System.Security.Cryptography;

namespace Malco.Launcher;

internal sealed class Updater(InstallRoot root, HttpClient http, TimeSpan stallTimeout)
{
    public async Task<byte[]> FetchAsync(Uri url, TimeSpan limit, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(limit);
        using var stream = new MemoryStream();
        try
        {
            await DownloadAsync(url, stream, null, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new UpdateException(FailureKind.Network, "no feed from " + url.Host + " within " + limit.TotalSeconds + "s");
        }
        return stream.ToArray();
    }

    public async Task<InstalledRelease> InstallAsync(
        Feed feed,
        Action<long, long>? progress,
        CancellationToken cancellation)
    {
        var final = Path.Combine(root.Versions, feed.Version);
        if (Directory.Exists(final)) final += "-" + feed.Sequence;

        var archive = final + ".zip.tmp";
        var staging = final + ".tmp";
        try
        {
            string hash;
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                await using (var file = Storage(() => new FileStream(archive, FileMode.Create, FileAccess.Write, FileShare.None)))
                {
                    await DownloadAsync(feed.Archive.Url, file, (received, chunk) =>
                    {
                        sha.AppendData(chunk.Span);
                        progress?.Invoke(received, feed.Archive.Length);
                    }, cancellation);
                    if (file.Length != feed.Archive.Length)
                    {
                        throw new UpdateException(FailureKind.Verification,
                            "archive length " + file.Length + " does not match " + feed.Archive.Length);
                    }
                }
                hash = Convert.ToHexStringLower(sha.GetHashAndReset());
            }
            if (!string.Equals(hash, feed.Archive.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new UpdateException(FailureKind.Verification, "archive SHA-256 does not match");
            }

            cancellation.ThrowIfCancellationRequested();
            Storage(() =>
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                ZipFile.ExtractToDirectory(archive, staging);
                StateStore.WriteMarker(staging, feed.Version, feed.Sequence);
                if (Directory.Exists(final)) Directory.Delete(final, true);
                Directory.Move(staging, final);
            });
            Log.Write("installed " + feed.Version + " (" + feed.Sequence + ")");
            return new InstalledRelease
            {
                Version = feed.Version,
                Sequence = feed.Sequence,
                Path = root.RelativePath(final)
            };
        }
        finally
        {
            TryDelete(() => File.Delete(archive));
            TryDelete(() => { if (Directory.Exists(staging)) Directory.Delete(staging, true); });
        }
    }

    private async Task DownloadAsync(
        Uri url,
        Stream destination,
        Action<long, ReadOnlyMemory<byte>>? received,
        CancellationToken cancellation)
    {
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        stall.CancelAfter(stallTimeout);
        try
        {
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stall.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new UpdateException(FailureKind.Network, url + " returned " + (int)response.StatusCode);
            }
            await using var body = await response.Content.ReadAsStreamAsync(stall.Token);
            var buffer = new byte[81920];
            long count = 0;
            while (true)
            {
                stall.CancelAfter(stallTimeout);
                var read = await body.ReadAsync(buffer, stall.Token);
                if (read == 0) break;
                await StorageAsync(() => destination.WriteAsync(buffer.AsMemory(0, read), cancellation).AsTask());
                count += read;
                received?.Invoke(count, buffer.AsMemory(0, read));
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new UpdateException(FailureKind.Network, "no data from " + url.Host + " for " + stallTimeout.TotalSeconds + "s");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw new UpdateException(FailureKind.Network, exception.Message, exception);
        }
    }

    private static T Storage<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new UpdateException(FailureKind.Storage, exception.Message, exception);
        }
        catch (InvalidDataException exception)
        {
            throw new UpdateException(FailureKind.Verification, exception.Message, exception);
        }
    }

    private static void Storage(Action action) => Storage(() => { action(); return 0; });

    private static async Task StorageAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new UpdateException(FailureKind.Storage, exception.Message, exception);
        }
    }

    private static void TryDelete(Action delete)
    {
        try { delete(); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
    }
}
