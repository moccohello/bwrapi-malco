using Xunit;

namespace Malco.Launcher.Tests;

public sealed class InstallTests
{
    private static readonly TimeSpan Stall = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task Release_is_downloaded_through_a_redirect_verified_and_unpacked()
    {
        using var root = new TempRoot();
        using var server = new TestServer();
        using var signer = new FeedSigner();
        using var http = new HttpClient();
        var archive = Zip.Create(("Malco.exe", "new"), ("bwrapi/runtime/win-x64/bwrapi_runtime.dll", "dll"));
        server.Serve("/releases/1.0.12/payload.zip", archive);
        server.Redirect("/latest/payload.zip", server.Url("/releases/1.0.12/payload.zip"));
        server.Serve("/feed/malco.json", signer.Sign(FeedSigner.Feed(14, "1.0.12", 0, server.Url("/latest/payload.zip"), archive)));
        var updater = new Updater(root.Install, http, Stall);

        var feed = FeedReader.Verify(
            await updater.FetchAsync(new Uri(server.Url("/feed/malco.json")), TimeSpan.FromSeconds(15), default), signer.PublicKey);
        long reported = 0;
        var installed = await updater.InstallAsync(feed, (received, _) => reported = received, default);

        Assert.Equal("versions/1.0.12", installed.Path);
        Assert.Equal(archive.Length, reported);
        Assert.Equal("new", File.ReadAllText(Path.Combine(root.Install.Versions, "1.0.12", "Malco.exe")));
        Assert.True(File.Exists(Path.Combine(root.Install.Versions, "1.0.12", "bwrapi", "runtime", "win-x64", "bwrapi_runtime.dll")));
        Assert.Equal(["1.0.12"], Directory.GetFileSystemEntries(root.Install.Versions).Select(Path.GetFileName));
        Assert.Equal(14, StateStore.ScanInstalled(root.Install).Single().Sequence);
    }

    [Fact]
    public async Task Archive_with_a_different_hash_is_not_installed()
    {
        using var root = new TempRoot();
        using var server = new TestServer();
        using var http = new HttpClient();
        var signedArchive = Zip.Create(("Malco.exe", "expected"));
        var servedArchive = Zip.Create(("Malco.exe", "replaced"));
        Assert.Equal(signedArchive.Length, servedArchive.Length);
        server.Serve("/payload.zip", servedArchive);
        using var signer = new FeedSigner();
        var feed = FeedReader.Verify(signer.Sign(FeedSigner.Feed(14, "1.0.12", 0, server.Url("/payload.zip"), signedArchive)), signer.PublicKey);

        var error = await Assert.ThrowsAsync<UpdateException>(() =>
            new Updater(root.Install, http, Stall).InstallAsync(feed, null, default));

        Assert.Equal(FailureKind.Verification, error.Kind);
        Assert.Empty(Directory.GetFileSystemEntries(root.Install.Versions));
    }

    [Fact]
    public async Task Leftover_folder_of_the_same_release_is_downloaded_again()
    {
        using var root = new TempRoot();
        using var server = new TestServer();
        using var signer = new FeedSigner();
        using var http = new HttpClient();
        var broken = Path.Combine(root.Install.Versions, "1.0.12");
        Directory.CreateDirectory(broken);
        File.WriteAllText(Path.Combine(broken, "Malco.exe"), "broken");
        StateStore.WriteMarker(broken, "1.0.12", 14);
        var archive = Zip.Create(("Malco.exe", "new"));
        server.Serve("/payload.zip", archive);
        var feed = FeedReader.Verify(signer.Sign(FeedSigner.Feed(14, "1.0.12", 0, server.Url("/payload.zip"), archive)), signer.PublicKey);

        var installed = await new Updater(root.Install, http, Stall).InstallAsync(feed, null, default);

        Assert.Equal("new", File.ReadAllText(Path.Combine(root.Install.FullPath(installed), "Malco.exe")));
    }

    [Fact]
    public async Task Feed_that_keeps_trickling_fails_at_the_overall_limit_as_a_network_problem()
    {
        using var root = new TempRoot();
        using var server = new TestServer();
        using var http = new HttpClient();
        server.Stall("/feed/malco.json", new byte[4096]);
        var started = DateTime.UtcNow;

        var error = await Assert.ThrowsAsync<UpdateException>(() =>
            new Updater(root.Install, http, TimeSpan.FromSeconds(30))
                .FetchAsync(new Uri(server.Url("/feed/malco.json")), TimeSpan.FromSeconds(1), default));

        Assert.Equal(FailureKind.Network, error.Kind);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Download_without_progress_fails_as_a_network_problem()
    {
        using var root = new TempRoot();
        using var server = new TestServer();
        using var http = new HttpClient();
        using var signer = new FeedSigner();
        var archive = Zip.Create(("Malco.exe", new string('x', 4096)));
        server.Stall("/payload.zip", archive);
        var feed = FeedReader.Verify(signer.Sign(FeedSigner.Feed(14, "1.0.12", 0, server.Url("/payload.zip"), archive)), signer.PublicKey);

        var error = await Assert.ThrowsAsync<UpdateException>(() =>
            new Updater(root.Install, http, TimeSpan.FromSeconds(1)).InstallAsync(feed, null, default));

        Assert.Equal(FailureKind.Network, error.Kind);
        Assert.Empty(Directory.GetFileSystemEntries(root.Install.Versions));
    }
}
