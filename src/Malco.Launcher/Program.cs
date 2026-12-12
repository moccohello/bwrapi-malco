using System.Diagnostics;
using System.Reflection;
using Malco.Telemetry;

namespace Malco.Launcher;

internal enum LauncherMode
{
    Start,
    ApplyUpdate,
    Check
}

internal static class Program
{
    private const string LauncherMutex = @"Local\Malco.Desktop.UpdateLauncher.v1";
    private static readonly TimeSpan LauncherWait = TimeSpan.FromSeconds(60);

    [STAThread]
    private static int Main(string[] args)
    {
        var mode = args.FirstOrDefault() switch
        {
            "--apply-update" => LauncherMode.ApplyUpdate,
            "--check" => LauncherMode.Check,
            _ => LauncherMode.Start
        };
        var root = new InstallRoot(Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory);
        Log.Open(root.Logs);
        Log.Write("launcher " + typeof(Program).Assembly.GetName().Version + " " + string.Join(' ', args));

        var texts = Texts.Resolve(root);
        using var mutex = mode == LauncherMode.ApplyUpdate
            ? LauncherLock.WaitOrAsk(LauncherMutex, LauncherWait, texts)
            : LauncherLock.Enter(LauncherMutex, TimeSpan.Zero);
        if (mutex == null)
        {
            Log.Write("another launcher is already running");
            return mode == LauncherMode.Check ? (int)CheckResult.Failed : 0;
        }

        var metadata = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .ToDictionary(attribute => attribute.Key, attribute => attribute.Value ?? "");
        try
        {
            using var session = new Session(
                root,
                texts,
                new Uri(metadata["MalcoFeedUrl"]),
                Convert.FromBase64String(metadata["MalcoFeedPublicKey"]),
                new MalcoProcess(texts.LanguageCode, mode == LauncherMode.ApplyUpdate));
            return session.Run(mode);
        }
        catch (Exception exception)
        {
            Log.Write("unexpected failure: " + exception);
            if (mode == LauncherMode.Check) return (int)CheckResult.Failed;
            using var window = new UpdateWindow(texts);
            Session.AskReinstall(window, texts.NoReleaseHeading, texts.NoReleaseMessage);
            return 1;
        }
    }
}

internal static class LauncherLock
{
    public static Mutex? Enter(string name, TimeSpan wait)
    {
        var mutex = new Mutex(true, name, out var created);
        if (created) return mutex;
        try
        {
            if (wait > TimeSpan.Zero && mutex.WaitOne(wait)) return mutex;
        }
        catch (AbandonedMutexException)
        {
            return mutex;
        }
        mutex.Dispose();
        return null;
    }

    public static Mutex? WaitOrAsk(string name, TimeSpan wait, Texts texts)
    {
        while (true)
        {
            var mutex = Enter(name, wait);
            if (mutex != null) return mutex;
            Log.Write("another launcher kept running for " + wait.TotalSeconds + "s");
            using var window = new UpdateWindow(texts);
            if (window.Ask(texts.BusyHeading, texts.BusyMessage, null, UiButton.Retry, UiButton.Close) != UiButton.Retry)
            {
                return null;
            }
        }
    }
}

internal sealed class Session(
    InstallRoot root,
    Texts texts,
    Uri feedUrl,
    byte[] publicKey,
    IMalcoRunner runner) : IDisposable
{
    public const string DownloadPage = "https://horangmalco.com/";
    private static readonly TimeSpan FeedTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StartupWatch = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan MalcoExitWait = TimeSpan.FromSeconds(60);

    private readonly HttpClient _http = CreateHttpClient();
    private readonly UpdateReport _report = new(root);
    private UpdateWindow? _window;

    private Updater Updater => new(root, _http, StallTimeout);
    private UpdateWindow Window => _window ??= new UpdateWindow(texts);

    public int Run(LauncherMode mode)
    {
        if (mode == LauncherMode.Check) return (int)Check();

        SelfUpdate.RemoveLeftovers(root);
        var state = StateStore.Load(root);
        Log.Write("current " + (state.Current?.Version ?? "none") + " (" + (state.Current?.Sequence ?? 0) + ")");

        if (mode == LauncherMode.ApplyUpdate)
        {
            while (!MalcoProcess.WaitForExit(MalcoExitWait))
            {
                Log.Write("Malco is still running after waiting");
                if (Window.Ask(texts.StillRunningHeading, texts.StillRunningMessage, null, UiButton.Retry, UiButton.Close)
                    != UiButton.Retry)
                {
                    return 0;
                }
            }
        }
        else if (MalcoProcess.IsRunning())
        {
            Log.Write("Malco is already running");
            return 0;
        }

        if (!CheckForUpdate(state, mode)) return 0;
        CloseWindow();
        StateStore.Cleanup(root, state);
        var pending = state.StartPending ? (Failed: state.Current, Previous: state.Previous) : default;
        var launched = UpdatePolicy.Launch(root, state, runner, StartupWatch);
        // Legacy payloads carry the old launcher, which cannot read this install layout.
        if (launched == LaunchResult.Started && state.Current != null && !StateStore.IsLegacyLayout(state.Current))
        {
            SelfUpdate.Apply(root, root.FullPath(state.Current));
        }
        if (state.Current != null) UninstallEntry.SetVersion(root, state.Current.Version);
        if (launched is LaunchResult.RolledBack or LaunchResult.BlockedAfterRollback && pending.Failed != null && pending.Previous != null)
        {
            _report.Result(pending.Previous.Version, pending.Failed.Version, TelemetryUpdateResult.RolledBack,
                pending.Previous.Sequence < state.RequiredSequence);
        }
        switch (launched)
        {
            case LaunchResult.BlockedAfterRollback:
                AskReinstall(Window, texts.StartFailedHeading, texts.StartFailedMessage);
                break;
            case LaunchResult.NoRelease:
            case LaunchResult.Failed:
                AskReinstall(Window, texts.NoReleaseHeading, texts.NoReleaseMessage);
                break;
        }
        return 0;
    }

    public void Dispose()
    {
        CloseWindow();
        _http.Dispose();
        _report.Dispose();
    }

    private CheckResult Check()
    {
        var state = StateStore.Load(root);
        var feed = FetchFeed(state);
        StateStore.Save(root, state);
        var result = UpdatePolicy.Check(state, feed);
        Log.Write("check " + result + (feed == null ? "" : " for " + feed.Version + " (" + feed.Sequence + ")"));
        if (result is CheckResult.Optional or CheckResult.Required) Console.Out.WriteLine(feed!.Version);
        return result;
    }

    private bool CheckForUpdate(InstallState state, LauncherMode mode)
    {
        while (true)
        {
            var feed = FetchFeed(state);
            var offer = UpdatePolicy.Decide(state, feed);
            StateStore.Save(root, state);
            Log.Write("offer " + offer + (feed == null ? "" : " for " + feed.Version + " (" + feed.Sequence + ")"));
            switch (offer)
            {
                case Offer.None:
                    return true;
                case Offer.Blocked:
                    var choice = Window.Ask(texts.BlockedHeading, texts.BlockedMessage, null,
                        UiButton.Retry, UiButton.Download, UiButton.Close);
                    if (choice == UiButton.Retry)
                    {
                        UpdatePolicy.RetryFailed(state);
                        continue;
                    }
                    if (choice == UiButton.Download) OpenDownloadPage();
                    return false;
                default:
                    return OfferUpdate(state, feed!, offer, mode);
            }
        }
    }

    private bool OfferUpdate(InstallState state, Feed feed, Offer offer, LauncherMode mode)
    {
        var required = offer == Offer.Required;
        var heading = texts.OfferHeading(feed.Version, required);
        var from = state.Current?.Version ?? "0";
        var message = texts.OfferMessage(required);
        var released = FeedReader.NotesBetween(feed, state.Current?.Sequence ?? 0, feed.Sequence);
        var notes = released.Count > 0 ? FeedReader.FormatNotes(released, texts.Korean) : null;
        UiButton[] offerButtons = required ? [UiButton.Update, UiButton.Close] : [UiButton.Update, UiButton.Later];
        var choice = UpdatePolicy.AsksBeforeInstall(offer, mode) ? Window.Ask(heading, message, notes, offerButtons) : UiButton.Update;
        var mandatory = offer != Offer.Optional;
        while (true)
        {
            switch (choice)
            {
                case UiButton.Later:
                    return true;
                case UiButton.Close:
                    return false;
                case UiButton.Download:
                    OpenDownloadPage();
                    return !required;
            }

            InstalledRelease? installed = null;
            var outcome = Window.Run(
                async (progress, cancellation) => installed = await Updater.InstallAsync(feed, progress, cancellation),
                out var error,
                heading,
                notes);
            if (outcome == WorkOutcome.Completed && installed != null)
            {
                _report.Result(from, feed.Version, TelemetryUpdateResult.Success, mandatory);
                UpdatePolicy.Activate(state, installed);
                StateStore.Save(root, state);
                return true;
            }
            if (outcome == WorkOutcome.Cancelled)
            {
                Log.Write("download cancelled");
                _report.Result(from, feed.Version, TelemetryUpdateResult.Cancelled, mandatory);
                choice = Window.Ask(heading, message, notes, offerButtons);
                continue;
            }

            var kind = error is UpdateException update ? update.Kind : FailureKind.Storage;
            Log.Write("update failed (" + kind + "): " + error?.Message + (error?.InnerException == null ? "" : " / " + error.InnerException.Message));
            _report.Result(from, feed.Version, Failure(kind), mandatory);
            choice = Window.Ask(texts.FailedHeading, texts.Failure(kind), null,
                UiButton.Retry, UiButton.Download, required ? UiButton.Close : UiButton.Later);
        }
    }

    private static TelemetryUpdateResult Failure(FailureKind kind) => kind switch
    {
        FailureKind.Network => TelemetryUpdateResult.NetworkFailed,
        FailureKind.Storage => TelemetryUpdateResult.SaveFailed,
        _ => TelemetryUpdateResult.VerificationFailed
    };

    private Feed? FetchFeed(InstallState state)
    {
        byte[]? bytes = null;
        try
        {
            if (_window == null)
            {
                bytes = Updater.FetchAsync(feedUrl, FeedTimeout, CancellationToken.None).GetAwaiter().GetResult();
            }
            else
            {
                var outcome = _window.Run(async (_, cancellation) =>
                    bytes = await Updater.FetchAsync(feedUrl, FeedTimeout, cancellation), out var error,
                    showProgress: false);
                if (outcome != WorkOutcome.Completed) throw error ?? new OperationCanceledException();
            }
            return UpdatePolicy.Accept(state, FeedReader.Verify(bytes!, publicKey));
        }
        catch (Exception exception) when (exception is UpdateException or OperationCanceledException)
        {
            Log.Write("feed unavailable: " + exception.Message);
            return null;
        }
    }

    public static void AskReinstall(UpdateWindow window, string heading, string message)
    {
        Log.Write("stopped: " + heading);
        if (window.Ask(heading, message, null, UiButton.Download, UiButton.Close) == UiButton.Download)
        {
            OpenDownloadPage();
        }
    }

    private void CloseWindow()
    {
        _window?.Dispose();
        _window = null;
    }

    private static void OpenDownloadPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(DownloadPage) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Write("could not open download page: " + exception.Message);
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(30) })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Malco.Launcher/" + typeof(Program).Assembly.GetName().Version);
        return client;
    }
}
