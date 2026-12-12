using System.ComponentModel;

namespace Malco.Launcher;

internal enum Offer
{
    None,
    Optional,
    Required,
    Handoff,
    Blocked
}

internal enum CheckResult
{
    UpToDate = 0,
    Optional = 10,
    Required = 11,
    Failed = 20
}

internal enum LaunchResult
{
    Started,
    RolledBack,
    BlockedAfterRollback,
    NoRelease,
    Failed
}

internal static class UpdatePolicy
{
    public const int StartAttempts = 3;

    public static Feed? Accept(InstallState state, Feed feed)
    {
        if (feed.Sequence < state.FeedSequence)
        {
            Log.Write("ignoring feed sequence " + feed.Sequence + " below accepted " + state.FeedSequence);
            return null;
        }
        state.FeedSequence = feed.Sequence;
        state.RequiredSequence = Math.Max(state.RequiredSequence, feed.RequiredSequence);
        return feed;
    }

    public static Offer Decide(InstallState state, Feed? feed)
    {
        var installed = state.Current?.Sequence ?? 0;
        var missing = state.Current == null || installed < state.RequiredSequence;
        var gaveUp = feed != null && feed.Sequence == state.FailedSequence && state.FailedAttempts >= StartAttempts;
        if (feed != null && feed.Sequence > installed && !gaveUp)
        {
            if (missing) return Offer.Required;
            return StateStore.IsLegacyLayout(state.Current!) ? Offer.Handoff : Offer.Optional;
        }
        return missing ? Offer.Blocked : Offer.None;
    }

    public static bool AsksBeforeInstall(Offer offer, LauncherMode mode) =>
        offer != Offer.Handoff && mode != LauncherMode.ApplyUpdate;

    public static void RetryFailed(InstallState state)
    {
        state.FailedSequence = 0;
        state.FailedAttempts = 0;
    }

    public static CheckResult Check(InstallState state, Feed? feed) => feed == null
        ? CheckResult.Failed
        : Decide(state, feed) switch
        {
            Offer.Optional => CheckResult.Optional,
            Offer.Required or Offer.Handoff => CheckResult.Required,
            _ => CheckResult.UpToDate
        };

    public static void Activate(InstallState state, InstalledRelease release)
    {
        if (state.Current?.Sequence == release.Sequence) return;
        state.Previous = state.Current;
        state.Current = release;
        state.StartPending = state.Previous != null;
    }

    public static LaunchResult Launch(InstallRoot root, InstallState state, IMalcoRunner runner, TimeSpan startupWatch)
    {
        if (state.Current == null) return LaunchResult.NoRelease;
        if (!state.StartPending)
        {
            try
            {
                runner.Start(root.FullPath(state.Current), TimeSpan.Zero);
                return LaunchResult.Started;
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
            {
                Log.Write("could not start Malco.exe: " + exception.Message);
                return LaunchResult.Failed;
            }
        }

        int? exitCode;
        try
        {
            exitCode = runner.Start(root.FullPath(state.Current), startupWatch);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            Log.Write("could not start new release: " + exception.Message);
            exitCode = -1;
        }
        if (exitCode is null or 0)
        {
            state.StartPending = false;
            StateStore.Save(root, state);
            return LaunchResult.Started;
        }

        var failed = state.Current;
        Log.Write("rolling back " + failed.Version + " (" + failed.Sequence + ") to " + state.Previous?.Version);
        state.FailedAttempts = state.FailedSequence == failed.Sequence ? state.FailedAttempts + 1 : 1;
        state.FailedSequence = failed.Sequence;
        state.Current = state.Previous;
        state.Previous = null;
        state.StartPending = false;
        StateStore.Save(root, state);
        StateStore.Cleanup(root, state);
        if (state.Current == null) return LaunchResult.NoRelease;
        if (state.RequiredSequence > state.Current.Sequence) return LaunchResult.BlockedAfterRollback;
        try
        {
            runner.Start(root.FullPath(state.Current), TimeSpan.Zero);
            return LaunchResult.RolledBack;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            Log.Write("could not start previous release: " + exception.Message);
            return LaunchResult.Failed;
        }
    }
}
