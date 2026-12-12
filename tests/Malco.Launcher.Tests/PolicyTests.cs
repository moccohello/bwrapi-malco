using Xunit;

namespace Malco.Launcher.Tests;

public sealed class PolicyTests
{
    private static Feed FeedOf(long sequence, long required) =>
        new() { Sequence = sequence, Version = "v" + sequence, RequiredSequence = required };

    private static InstallState Installed(long sequence) =>
        new() { Current = new InstalledRelease { Version = "v" + sequence, Sequence = sequence, Path = "versions/v" + sequence } };

    [Fact]
    public void Malco_is_told_when_an_update_restarts_it()
    {
        Assert.Equal(["--from-launcher"], new MalcoProcess("en", false).StartInfo("release").ArgumentList);
        Assert.Equal(["--from-launcher", "--restarted"], new MalcoProcess("en", true).StartInfo("release").ArgumentList);
    }

    [Fact]
    public void Update_is_required_only_while_the_installed_sequence_is_below_required_sequence()
    {
        var below = Installed(12);
        var feed = UpdatePolicy.Accept(below, FeedOf(14, 13))!;
        Assert.Equal(Offer.Required, UpdatePolicy.Decide(below, feed));

        var atRequired = Installed(13);
        Assert.Equal(Offer.Optional, UpdatePolicy.Decide(atRequired, UpdatePolicy.Accept(atRequired, FeedOf(14, 13))));

        var latest = Installed(14);
        Assert.Equal(Offer.None, UpdatePolicy.Decide(latest, UpdatePolicy.Accept(latest, FeedOf(14, 13))));
    }

    [Fact]
    public void Only_a_plain_start_asks_before_installing()
    {
        Assert.True(UpdatePolicy.AsksBeforeInstall(Offer.Optional, LauncherMode.Start));
        Assert.True(UpdatePolicy.AsksBeforeInstall(Offer.Required, LauncherMode.Start));
        Assert.False(UpdatePolicy.AsksBeforeInstall(Offer.Handoff, LauncherMode.Start));
        Assert.False(UpdatePolicy.AsksBeforeInstall(Offer.Optional, LauncherMode.ApplyUpdate));
        Assert.False(UpdatePolicy.AsksBeforeInstall(Offer.Required, LauncherMode.ApplyUpdate));
    }

    [Fact]
    public void Remembered_requirement_blocks_start_when_the_feed_cannot_be_read()
    {
        var state = Installed(12);
        UpdatePolicy.Accept(state, FeedOf(14, 13));

        Assert.Equal(Offer.Blocked, UpdatePolicy.Decide(state, null));
        Assert.Equal(Offer.None, UpdatePolicy.Decide(Installed(12), null));
    }

    [Fact]
    public void Release_that_failed_to_start_is_offered_again_until_it_failed_three_times()
    {
        var optional = Installed(12);
        optional.FailedSequence = 14;
        optional.FailedAttempts = UpdatePolicy.StartAttempts - 1;
        Assert.Equal(Offer.Optional, UpdatePolicy.Decide(optional, UpdatePolicy.Accept(optional, FeedOf(14, 0))));
        optional.FailedAttempts = UpdatePolicy.StartAttempts;
        Assert.Equal(Offer.None, UpdatePolicy.Decide(optional, UpdatePolicy.Accept(optional, FeedOf(14, 0))));
        Assert.Equal(Offer.Optional, UpdatePolicy.Decide(optional, UpdatePolicy.Accept(optional, FeedOf(15, 0))));

        var required = Installed(12);
        required.FailedSequence = 14;
        required.FailedAttempts = UpdatePolicy.StartAttempts;
        Assert.Equal(Offer.Blocked, UpdatePolicy.Decide(required, UpdatePolicy.Accept(required, FeedOf(14, 14))));
    }

    [Fact]
    public void Each_failed_start_of_the_same_release_is_counted()
    {
        using var root = new TempRoot();
        var state = new InstallState { Current = root.AddRelease("1.0.11", 12) };
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            UpdatePolicy.Activate(state, root.AddRelease("1.0.12", 14));
            UpdatePolicy.Launch(root.Install, state, new FakeRunner(3, null), TimeSpan.FromSeconds(20));
            Assert.Equal(attempt, state.FailedAttempts);
        }

        UpdatePolicy.Activate(state, root.AddRelease("1.0.13", 15));
        UpdatePolicy.Launch(root.Install, state, new FakeRunner(3, null), TimeSpan.FromSeconds(20));
        Assert.Equal(15, state.FailedSequence);
        Assert.Equal(1, state.FailedAttempts);
    }

    [Fact]
    public void Retry_after_a_block_offers_the_failed_required_release_again()
    {
        var state = Installed(12);
        state.FailedSequence = 14;
        state.FailedAttempts = UpdatePolicy.StartAttempts;
        var feed = UpdatePolicy.Accept(state, FeedOf(14, 14));
        Assert.Equal(Offer.Blocked, UpdatePolicy.Decide(state, feed));

        UpdatePolicy.RetryFailed(state);

        Assert.Equal(Offer.Required, UpdatePolicy.Decide(state, feed));
    }

    [Fact]
    public void New_release_that_exits_with_an_error_is_rolled_back_and_the_previous_one_started()
    {
        using var root = new TempRoot();
        var state = new InstallState { Current = root.AddRelease("1.0.11", 12) };
        UpdatePolicy.Activate(state, root.AddRelease("1.0.12", 14));
        var runner = new FakeRunner(3, null);

        var result = UpdatePolicy.Launch(root.Install, state, runner, TimeSpan.FromSeconds(20));

        Assert.Equal(LaunchResult.RolledBack, result);
        Assert.Equal(12, state.Current!.Sequence);
        Assert.Equal(14, state.FailedSequence);
        Assert.False(state.StartPending);
        Assert.Equal(TimeSpan.FromSeconds(20), runner.Starts[0].Watch);
        Assert.EndsWith("1.0.11", runner.Starts[1].Directory);
        Assert.False(Directory.Exists(Path.Combine(root.Install.Versions, "1.0.12")));
        Assert.Equal(12, StateStore.Load(root.Install).Current!.Sequence);
    }

    [Fact]
    public void Required_release_that_fails_to_start_leaves_nothing_running()
    {
        using var root = new TempRoot();
        var state = new InstallState { Current = root.AddRelease("1.0.11", 12), RequiredSequence = 14 };
        UpdatePolicy.Activate(state, root.AddRelease("1.0.12", 14));
        var runner = new FakeRunner(1);

        var result = UpdatePolicy.Launch(root.Install, state, runner, TimeSpan.FromSeconds(20));

        Assert.Equal(LaunchResult.BlockedAfterRollback, result);
        Assert.Single(runner.Starts);
        Assert.Equal(Offer.Required, UpdatePolicy.Decide(state, UpdatePolicy.Accept(state, FeedOf(14, 14))));
    }

    [Fact]
    public void New_release_that_keeps_running_becomes_the_confirmed_current()
    {
        using var root = new TempRoot();
        var state = new InstallState { Current = root.AddRelease("1.0.11", 12) };
        UpdatePolicy.Activate(state, root.AddRelease("1.0.12", 14));
        var runner = new FakeRunner(null, null);

        Assert.Equal(LaunchResult.Started, UpdatePolicy.Launch(root.Install, state, runner, TimeSpan.FromSeconds(20)));
        Assert.False(state.StartPending);
        Assert.Equal(12, state.Previous!.Sequence);

        UpdatePolicy.Launch(root.Install, state, runner, TimeSpan.FromSeconds(20));
        Assert.Equal(TimeSpan.Zero, runner.Starts[1].Watch);
    }

    [Fact]
    public void Check_answers_with_the_exit_code_the_running_Malco_reads()
    {
        var optional = Installed(13);
        var required = Installed(12);
        var latest = Installed(14);

        Assert.Equal(CheckResult.UpToDate, UpdatePolicy.Check(latest, UpdatePolicy.Accept(latest, FeedOf(14, 13))));
        Assert.Equal(CheckResult.Optional, UpdatePolicy.Check(optional, UpdatePolicy.Accept(optional, FeedOf(14, 13))));
        Assert.Equal(CheckResult.Required, UpdatePolicy.Check(required, UpdatePolicy.Accept(required, FeedOf(14, 13))));
        Assert.Equal(CheckResult.Failed, UpdatePolicy.Check(latest, null));
        Assert.Equal(CheckResult.Failed, UpdatePolicy.Check(required, null));
    }
}
