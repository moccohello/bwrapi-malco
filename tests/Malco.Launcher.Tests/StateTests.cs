using System.Text;
using System.Text.Json;
using Xunit;

namespace Malco.Launcher.Tests;

public sealed class StateTests
{
    private const string Hash11 = "1111111111111111111111111111111111111111111111111111111111111111";
    private const string Hash12 = "2222222222222222222222222222222222222222222222222222222222222222";

    [Fact]
    public void Legacy_install_is_taken_over_and_its_old_files_removed()
    {
        using var root = new TempRoot();
        var install = root.Install;
        var lkg = AddLegacyRelease(install, 11, Hash11, "1.0.10");
        var current = AddLegacyRelease(install, 12, Hash12, "1.0.11");
        File.WriteAllText(Path.Combine(install.StateDirectory, "install-state.json"), $$"""
            {
              "schema": "malco.install-state.v2",
              "generation": 4,
              "highest_accepted_sequence": 12,
              "current": { "sequence": 12, "manifest_sha256": "{{Hash12}}" },
              "last_known_good": { "sequence": 11, "manifest_sha256": "{{Hash11}}" },
              "pending": null,
              "last_rollback": null
            }
            """);
        File.WriteAllText(Path.Combine(install.StateDirectory, "staged-update.json"), "{}");
        Directory.CreateDirectory(Path.Combine(install.StateDirectory, "startup"));
        Directory.CreateDirectory(Path.Combine(install.Root, "staging"));
        File.WriteAllText(Path.Combine(install.Root, "launcher-policy.json"), "{}");
        File.WriteAllText(Path.Combine(install.Root, ".malco-install-root"), "malco-install-root=1\r\n");

        var state = StateStore.Load(install);

        Assert.Equal("1.0.11", state.Current!.Version);
        Assert.Equal(12, state.Current.Sequence);
        Assert.Equal("versions/" + current + "/payload", state.Current.Path);
        Assert.Equal("versions/" + lkg + "/payload", state.Previous!.Path);
        Assert.Equal(12, state.FeedSequence);
        Assert.False(state.StartPending);
        Assert.True(StateStore.IsLaunchable(install, state.Current));
        Assert.False(File.Exists(Path.Combine(install.StateDirectory, "install-state.json")));
        Assert.False(File.Exists(Path.Combine(install.StateDirectory, "staged-update.json")));
        Assert.False(Directory.Exists(Path.Combine(install.StateDirectory, "startup")));
        Assert.False(Directory.Exists(Path.Combine(install.Root, "staging")));
        Assert.False(File.Exists(Path.Combine(install.Root, "launcher-policy.json")));
        Assert.True(File.Exists(install.StatePath));

        var reloaded = StateStore.Load(install);
        Assert.Equal(state.Current.Path, reloaded.Current!.Path);
    }

    [Fact]
    public void Install_root_marker_stays_while_a_legacy_release_is_current_or_previous()
    {
        using var root = new TempRoot();
        var install = root.Install;
        AddLegacyRelease(install, 12, Hash12, "1.0.11");
        File.WriteAllText(Path.Combine(install.StateDirectory, "install-state.json"), "{ \"current\": { \"sequence\": 12 } }");
        File.WriteAllText(install.LegacyMarker, "malco-install-root=1\r\n");
        var marker = install.LegacyMarker;

        var state = StateStore.Load(install);
        StateStore.Cleanup(install, state);
        Assert.True(StateStore.IsLegacyLayout(state.Current!));
        Assert.True(File.Exists(marker));

        UpdatePolicy.Activate(state, root.AddRelease("1.0.12", 14));
        StateStore.Cleanup(install, state);
        Assert.True(File.Exists(marker));
        Assert.True(Directory.Exists(Path.Combine(install.Versions, state.Previous!.Path.Split('/')[1])));

        UpdatePolicy.Activate(state, root.AddRelease("1.0.13", 15));
        StateStore.Cleanup(install, state);
        Assert.False(File.Exists(marker));
    }

    [Fact]
    public void Legacy_current_release_hands_off_to_any_newer_release_and_starts_offline()
    {
        var legacy = new InstalledRelease { Version = "1.0.11", Sequence = 12, Path = "versions/" + 12.ToString("D20") + "-" + Hash12 + "/payload" };
        var state = new InstallState { Current = legacy };

        Assert.Equal(Offer.Handoff, UpdatePolicy.Decide(state, UpdatePolicy.Accept(state, FeedOfSequence(14))));
        Assert.Equal(CheckResult.Required, UpdatePolicy.Check(state, FeedOfSequence(14)));
        Assert.Equal(Offer.None, UpdatePolicy.Decide(state, null));
        Assert.Equal(Offer.None, UpdatePolicy.Decide(state, FeedOfSequence(12)));

        state.Current = new InstalledRelease { Version = "1.0.12", Sequence = 14, Path = "versions/1.0.12" };
        Assert.Equal(Offer.Optional, UpdatePolicy.Decide(state, FeedOfSequence(15)));
    }

    [Fact]
    public void Migration_does_not_run_again_and_only_removes_leftover_legacy_files()
    {
        using var root = new TempRoot();
        var install = root.Install;
        AddLegacyRelease(install, 12, Hash12, "1.0.11");
        File.WriteAllText(Path.Combine(install.StateDirectory, "staged-update.json"), "{}");
        var first = StateStore.Load(install);
        first.FeedSequence = 99;
        first.RequiredSequence = 12;
        StateStore.Save(install, first);
        File.WriteAllText(Path.Combine(install.StateDirectory, "staged-update.json"), "{}");
        File.WriteAllText(Path.Combine(install.StateDirectory, "install-state.json"), "{ \"highest_accepted_sequence\": 1 }");
        Directory.CreateDirectory(Path.Combine(install.Root, "staging"));

        var second = StateStore.Load(install);

        Assert.Equal(99, second.FeedSequence);
        Assert.Equal(12, second.RequiredSequence);
        Assert.False(File.Exists(Path.Combine(install.StateDirectory, "staged-update.json")));
        Assert.False(File.Exists(Path.Combine(install.StateDirectory, "install-state.json")));
        Assert.False(Directory.Exists(Path.Combine(install.Root, "staging")));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{ \"current\": {}, \"last_known_good\": { \"sequence\": \"x\" }, \"last_rollback\": { \"from\": {} } }")]
    [InlineData("{ \"highest_accepted_sequence\": \"x\", \"pending\": 3 }")]
    [InlineData("{ not json")]
    public void Unreadable_legacy_state_recovers_from_the_installed_releases(string legacy)
    {
        using var root = new TempRoot();
        AddLegacyRelease(root.Install, 11, Hash11, "1.0.10");
        AddLegacyRelease(root.Install, 12, Hash12, "1.0.11");
        File.WriteAllText(Path.Combine(root.Install.StateDirectory, "install-state.json"), legacy);

        var state = StateStore.Load(root.Install);

        Assert.Equal(12, state.Current!.Sequence);
        Assert.Equal(11, state.Previous!.Sequence);
        Assert.False(File.Exists(Path.Combine(root.Install.StateDirectory, "install-state.json")));
    }

    [Fact]
    public void Legacy_required_rollback_keeps_the_failed_release_required()
    {
        using var root = new TempRoot();
        AddLegacyRelease(root.Install, 11, Hash11, "1.0.10");
        File.WriteAllText(Path.Combine(root.Install.StateDirectory, "install-state.json"), $$"""
            {
              "highest_accepted_sequence": 12,
              "current": { "sequence": 11, "manifest_sha256": "{{Hash11}}" },
              "last_known_good": null,
              "pending": null,
              "last_rollback": {
                "from": { "sequence": 12, "manifest_sha256": "{{Hash12}}" },
                "to": { "sequence": 11, "manifest_sha256": "{{Hash11}}" },
                "update_requirement": "required"
              }
            }
            """);

        var state = StateStore.Load(root.Install);

        Assert.Equal(11, state.Current!.Sequence);
        Assert.Equal(12, state.FailedSequence);
        Assert.Equal(Offer.Blocked, UpdatePolicy.Decide(state, null));
    }

    [Fact]
    public void Missing_or_broken_state_is_rebuilt_from_the_newest_installed_release()
    {
        using var root = new TempRoot();
        root.AddRelease("1.0.11", 12);
        root.AddRelease("1.0.12", 14);
        root.AddRelease("1.0.10", 11);
        File.WriteAllText(root.Install.StatePath, "{ not json");

        var broken = StateStore.Load(root.Install);

        Assert.Equal(14, broken.Current!.Sequence);
        Assert.Equal("versions/1.0.12", broken.Current.Path);
        Assert.Equal(12, broken.Previous!.Sequence);

        File.Delete(root.Install.StatePath);
        var missing = StateStore.Load(root.Install);

        Assert.Equal(14, missing.Current!.Sequence);
        Assert.Equal(12, missing.Previous!.Sequence);
    }

    [Fact]
    public void Saved_state_is_replaced_whole_and_leaves_no_temporary_file()
    {
        using var root = new TempRoot();
        StateStore.Save(root.Install, new InstallState { FeedSequence = 5 });
        StateStore.Save(root.Install, new InstallState { FeedSequence = 6 });

        Assert.Equal(6, StateStore.Load(root.Install).FeedSequence);
        Assert.Equal(["install.json"], Directory.GetFiles(root.Install.StateDirectory).Select(Path.GetFileName));
    }

    [Fact]
    public void Release_placed_by_setup_is_adopted_even_when_it_failed_before()
    {
        using var root = new TempRoot();
        StateStore.Save(root.Install, new InstallState { Current = root.AddRelease("1.0.11", 12), FailedSequence = 14 });
        root.AddRelease("1.0.12", 14);

        var state = StateStore.Load(root.Install);

        Assert.Equal(14, state.Current!.Sequence);
        Assert.Equal(0, state.FailedSequence);
    }

    [Fact]
    public void Missing_previous_release_cancels_the_pending_start_and_the_new_release_survives_a_failed_run()
    {
        using var root = new TempRoot();
        var current = root.AddRelease("1.0.12", 14);
        StateStore.Save(root.Install, new InstallState
        {
            Current = current,
            Previous = new InstalledRelease { Version = "1.0.11", Sequence = 12, Path = "versions/1.0.11" },
            StartPending = true
        });
        var state = StateStore.Load(root.Install);
        var runner = new FakeRunner(1);

        var result = UpdatePolicy.Launch(root.Install, state, runner, TimeSpan.FromSeconds(20));

        Assert.False(state.StartPending);
        Assert.Equal(LaunchResult.Started, result);
        Assert.Equal(14, state.Current!.Sequence);
        Assert.True(Directory.Exists(Path.Combine(root.Install.Versions, "1.0.12")));
    }

    [Fact]
    public void Cleanup_removes_nothing_when_there_is_no_release_to_keep()
    {
        using var root = new TempRoot();
        root.AddRelease("1.0.12", 14);
        var state = new InstallState { StartPending = true };
        var runner = new FakeRunner(1);
        state.Current = StateStore.ScanInstalled(root.Install).Single();

        Assert.Equal(LaunchResult.NoRelease, UpdatePolicy.Launch(root.Install, state, runner, TimeSpan.FromSeconds(20)));
        Assert.Null(state.Current);
        Assert.True(Directory.Exists(Path.Combine(root.Install.Versions, "1.0.12")));

        StateStore.Cleanup(root.Install, state);
        Assert.True(Directory.Exists(Path.Combine(root.Install.Versions, "1.0.12")));
    }

    [Fact]
    public void Newer_release_placed_by_setup_is_adopted_with_the_old_one_as_fallback()
    {
        using var root = new TempRoot();
        var state = new InstallState { Current = root.AddRelease("1.0.11", 12), FeedSequence = 12 };
        StateStore.Save(root.Install, state);
        root.AddRelease("1.0.12", 14);

        var loaded = StateStore.Load(root.Install);

        Assert.Equal(14, loaded.Current!.Sequence);
        Assert.Equal(12, loaded.Previous!.Sequence);
        Assert.True(loaded.StartPending);
    }

    [Fact]
    public void Cleanup_keeps_only_current_and_previous_releases()
    {
        using var root = new TempRoot();
        var state = new InstallState { Current = root.AddRelease("1.0.12", 14), Previous = root.AddRelease("1.0.11", 12) };
        root.AddRelease("1.0.10", 11);
        Directory.CreateDirectory(Path.Combine(root.Install.Versions, "1.0.13.tmp"));
        File.WriteAllText(Path.Combine(root.Install.Versions, "1.0.13.zip.tmp"), "partial");

        StateStore.Cleanup(root.Install, state);

        Assert.Equal(["1.0.11", "1.0.12"], Directory.GetFileSystemEntries(root.Install.Versions).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void Launcher_replaces_itself_from_the_installed_release()
    {
        using var root = new TempRoot();
        File.WriteAllText(root.Install.Launcher, "old launcher");
        var release = Path.Combine(root.Install.Versions, "1.0.12");
        Directory.CreateDirectory(Path.Combine(release, "launcher"));
        File.WriteAllText(Path.Combine(release, "launcher", InstallRoot.LauncherName), "new launcher");

        SelfUpdate.Apply(root.Install, release);
        Assert.Equal("new launcher", File.ReadAllText(root.Install.Launcher));
        Assert.Equal("old launcher", File.ReadAllText(root.Install.OldLauncher));

        SelfUpdate.RemoveLeftovers(root.Install);
        SelfUpdate.Apply(root.Install, release);
        Assert.False(File.Exists(root.Install.OldLauncher));
    }

    [Fact]
    public void Launcher_replacement_interrupted_while_staging_leaves_the_old_launcher_whole()
    {
        using var root = new TempRoot();
        File.WriteAllText(root.Install.Launcher, "old launcher");
        File.WriteAllText(root.Install.NewLauncher, "partial");
        var release = ReleaseWithLauncher(root, "new launcher");

        SelfUpdate.Apply(root.Install, release);

        Assert.Equal("new launcher", File.ReadAllText(root.Install.Launcher));
        Assert.False(File.Exists(root.Install.NewLauncher));
    }

    [Fact]
    public void Launcher_replacement_that_cannot_swap_leaves_the_old_launcher_whole()
    {
        using var root = new TempRoot();
        File.WriteAllText(root.Install.Launcher, "old launcher");
        var release = ReleaseWithLauncher(root, "new launcher");
        using var lockedBackup = new FileStream(root.Install.OldLauncher, FileMode.Create, FileAccess.Write, FileShare.None);

        SelfUpdate.Apply(root.Install, release);

        Assert.Equal("old launcher", File.ReadAllText(root.Install.Launcher));
        Assert.False(File.Exists(root.Install.NewLauncher));
    }

    [Fact]
    public void Launcher_replacement_finishes_when_the_launcher_file_is_gone()
    {
        using var root = new TempRoot();
        File.WriteAllText(root.Install.OldLauncher, "old launcher");
        File.WriteAllText(root.Install.NewLauncher, "partial");
        var release = ReleaseWithLauncher(root, "new launcher");

        SelfUpdate.Apply(root.Install, release);

        Assert.Equal("new launcher", File.ReadAllText(root.Install.Launcher));
    }

    [Fact]
    public void Uninstall_entry_belongs_only_to_the_install_root_it_names()
    {
        using var root = new TempRoot();

        Assert.True(UninstallEntry.IsFor(root.Install, root.Install.Root.ToUpperInvariant() + "\\"));
        Assert.False(UninstallEntry.IsFor(root.Install, Path.Combine(root.Path, "Other")));
        Assert.False(UninstallEntry.IsFor(root.Install, null));
    }

    [Fact]
    public void State_that_cannot_be_saved_does_not_stop_the_launcher()
    {
        using var root = new TempRoot();
        StateStore.Save(root.Install, new InstallState { FeedSequence = 5 });
        using (new FileStream(root.Install.StatePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            StateStore.Save(root.Install, new InstallState { FeedSequence = 6 });
        }

        Assert.Equal(5, StateStore.Load(root.Install).FeedSequence);
    }

    [Fact]
    public void Release_path_written_with_backslashes_is_kept_by_cleanup()
    {
        using var root = new TempRoot();
        root.AddRelease("1.0.12", 14);
        File.WriteAllText(root.Install.StatePath,
            """{ "current": { "version": "1.0.12", "sequence": 14, "path": "versions\\1.0.12" } }""");

        var state = StateStore.Load(root.Install);
        StateStore.Cleanup(root.Install, state);

        Assert.True(Directory.Exists(Path.Combine(root.Install.Versions, "1.0.12")));
    }

    [Theory]
    [InlineData("""{ "current": { "version": null, "sequence": 14, "path": "versions/1.0.12" } }""")]
    [InlineData("""{ "current": "versions/1.0.12" }""")]
    public void Mistyped_state_is_rebuilt_from_the_installed_releases(string json)
    {
        using var root = new TempRoot();
        root.AddRelease("1.0.12", 14);
        File.WriteAllText(root.Install.StatePath, json);

        Assert.Equal("1.0.12", StateStore.Load(root.Install).Current!.Version);
    }

    [Fact]
    public void Failed_release_that_cannot_be_deleted_is_not_taken_back_on_the_next_start()
    {
        using var root = new TempRoot();
        var state = new InstallState { Current = root.AddRelease("1.0.11", 12) };
        UpdatePolicy.Activate(state, root.AddRelease("1.0.12", 14));
        StateStore.Save(root.Install, state);

        using (new FileStream(Path.Combine(root.Install.Versions, "1.0.12", "Malco.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(LaunchResult.RolledBack,
                UpdatePolicy.Launch(root.Install, state, new FakeRunner(3, null), TimeSpan.FromSeconds(20)));
        }
        var next = StateStore.Load(root.Install);

        Assert.Equal(12, next.Current!.Sequence);
        Assert.Equal(14, next.FailedSequence);
        Assert.Equal(1, next.FailedAttempts);
    }

    [Fact]
    public async Task Apply_update_waits_a_bounded_time_for_the_running_launcher_while_other_modes_give_up()
    {
        var name = @"Local\Malco.Launcher.Tests." + Guid.NewGuid().ToString("N");
        using var held = new ManualResetEventSlim();
        using var finish = new ManualResetEventSlim();
        var holder = Task.Run(() =>
        {
            using var mutex = LauncherLock.Enter(name, TimeSpan.Zero)!;
            held.Set();
            finish.Wait();
            mutex.ReleaseMutex();
        });
        held.Wait();

        Assert.Null(LauncherLock.Enter(name, TimeSpan.Zero));
        Assert.Null(LauncherLock.Enter(name, TimeSpan.FromMilliseconds(100)));
        var waiting = Task.Run(() =>
        {
            using var mutex = LauncherLock.Enter(name, TimeSpan.FromSeconds(30));
            return mutex != null;
        });
        await Task.Delay(300);
        Assert.False(waiting.IsCompleted);

        finish.Set();
        await holder;
        Assert.True(await waiting.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private static string ReleaseWithLauncher(TempRoot root, string content)
    {
        var release = Path.Combine(root.Install.Versions, "1.0.12");
        Directory.CreateDirectory(Path.Combine(release, "launcher"));
        File.WriteAllText(Path.Combine(release, "launcher", InstallRoot.LauncherName), content);
        return release;
    }

    private static Feed FeedOfSequence(long sequence) => new() { Sequence = sequence, Version = "v" + sequence };

    private static string AddLegacyRelease(InstallRoot install, long sequence, string hash, string version)
    {
        var name = sequence.ToString("D20") + "-" + hash;
        var payload = Path.Combine(install.Versions, name, "payload");
        Directory.CreateDirectory(payload);
        File.WriteAllText(Path.Combine(payload, "Malco.exe"), version);
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new { schema = "malco.release.v2", sequence, version, files = Array.Empty<object>() });
        File.WriteAllText(Path.Combine(install.Versions, name, "release-envelope.json"), JsonSerializer.Serialize(new
        {
            schema = "malco.signed-release-envelope.v1",
            signed = Convert.ToBase64String(manifest),
            signature = Convert.ToBase64String(Encoding.ASCII.GetBytes(new string('s', 64)))
        }));
        return name;
    }
}
