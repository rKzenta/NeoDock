using Avalonia.Threading;
using NeoDock.Core.Updates;

namespace NeoDock.App;

public enum UpdateState { Idle, Checking, UpToDate, Available, Downloading, Failed }

/// <summary>
/// Checks GitHub Releases (on start, then daily, and on demand) and installs a newer MSI after the user confirmed.
/// All state changes are raised on the UI thread.
/// </summary>
public sealed class UpdateManager
{
    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private readonly DockManager _manager;
    private readonly GitHubUpdateSource _source;
    private readonly DispatcherTimer _timer = new();
    private bool _busy;

    public UpdateManager(DockManager manager, Version current)
    {
        _manager = manager;
        Current = current;
        _source = new GitHubUpdateSource("rKzenta/NeoDock", current.ToString(3));
        _timer.Tick += (_, _) =>
        {
            _timer.Interval = Interval;
            _ = CheckAsync(false);
        };
    }

    public Version Current { get; }
    public UpdateState State { get; private set; }
    public UpdateInfo? Available { get; private set; }
    public double Progress { get; private set; }
    public string? Error { get; private set; }

    public event Action? Changed;

    /// <summary>Starts or stops the periodic check according to <c>AppConfig.CheckForUpdates</c>.</summary>
    public void ApplyAutoCheck()
    {
        _timer.Stop();
        if (!_manager.Config.CheckForUpdates) return;
        _timer.Interval = FirstCheckDelay;
        _timer.Start();
    }

    private void Set(UpdateState state, string? error = null)
    {
        State = state;
        Error = error;
        Changed?.Invoke();
    }

    /// <summary>Asks GitHub for the latest release. An automatic check that fails leaves the state alone.</summary>
    public async Task CheckAsync(bool manual)
    {
        if (_busy) return;
        _busy = true;
        var before = (State, Error);
        try
        {
            if (manual) Set(UpdateState.Checking);
            Available = await _source.CheckAsync(Current);
            Set(Available != null ? UpdateState.Available : UpdateState.UpToDate);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"Update check failed: {ex.Message}");
            if (manual) Set(UpdateState.Failed, ex.Message);
            else (State, Error) = before;
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Downloads the installer, starts it with a progress bar only and exits so the MSI can replace the files.</summary>
    public async Task InstallAsync()
    {
        if (_busy || Available is not { } update) return;
        _busy = true;
        try
        {
            Progress = 0;
            Set(UpdateState.Downloading);
            var progress = new Progress<double>(p =>
            {
                // Rebuilding the page for every chunk would be wasteful; one step per percent is enough.
                var changed = (int)(p * 100) != (int)(Progress * 100);
                Progress = p;
                if (changed) Changed?.Invoke();
            });
            var msi = await _source.DownloadAsync(update, progress);

            // The MSI closes NeoDock itself if it is still running and starts the new version when it is done;
            // exiting first just frees the single-instance mutex and the files sooner.
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("msiexec.exe", $"/i \"{msi}\" /passive /norestart")
            {
                UseShellExecute = true,
            });
            _manager.Shutdown();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"Update install failed: {ex.Message}");
            Set(UpdateState.Failed, ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }
}
