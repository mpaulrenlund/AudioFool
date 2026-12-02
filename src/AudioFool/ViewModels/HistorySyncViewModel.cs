using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AudioFool.Core.History;
using AudioFool.Core.Settings;

namespace AudioFool.ViewModels;

/// <summary>
/// Backs <see cref="HistorySyncWindow"/> (Settings › History Sync…, 2026-12-02):
/// the private GitHub repository and the token Listening History syncs the
/// desktop's and the phone's listens through, a sync on demand, and how the last
/// one went. Replaces the Last.fm window, built from its parts.
/// </summary>
public sealed partial class HistorySyncViewModel : ObservableObject
{
    public const string NewRepositoryUrl = "https://github.com/new";
    public const string NewTokenUrl = "https://github.com/settings/personal-access-tokens/new";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly AppSettings _settings;
    private readonly IHistorySync _sync;
    private readonly Action _reconfigure;
    private readonly TimeProvider _clock;

    /// <param name="reconfigure">Has the main window pick up the saved repository and token.</param>
    public HistorySyncViewModel(AppSettings settings, IHistorySync sync, Action reconfigure, TimeProvider? clock = null)
    {
        _settings = settings;
        _sync = sync;
        _reconfigure = reconfigure;
        _clock = clock ?? TimeProvider.System;

        _repo = settings.HistoryRepo ?? "";
        _token = settings.HistoryToken ?? "";
        _error = sync.Error;
        _status = StatusLine();
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveAndSyncCommand))]
    private string _repo;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveAndSyncCommand))]
    private string _token;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveAndSyncCommand), nameof(StopSyncingCommand))]
    private bool _isSyncing;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string _status;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopSyncingCommand))]
    private bool _isSetUp;

    public string NewRepository => NewRepositoryUrl;
    public string NewToken => NewTokenUrl;

    private bool CanSave() => !IsSyncing && Repo.Trim().Length > 0 && Token.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAndSyncAsync()
    {
        if (GitHubContents.RepoFromInput(Repo) is not { } repo)
        {
            Error = "That isn't a repository. Type it as owner/name, or paste its address from GitHub.";
            return;
        }

        Repo = repo;
        _settings.HistoryRepo = repo;
        _settings.HistoryToken = Token.Trim();
        _settings.Save();
        _reconfigure();

        Error = null;
        IsSyncing = true;
        Status = "Syncing with GitHub…";
        try
        {
            await _sync.SyncAsync();
        }
        finally
        {
            IsSyncing = false;
            Error = _sync.Error;
            Status = StatusLine();
        }
    }

    private bool CanStop() => !IsSyncing && IsSetUp;

    /// <summary>Forgets the token here; the repository and its listens are left as they are.</summary>
    [RelayCommand(CanExecute = nameof(CanStop))]
    private void StopSyncing()
    {
        _settings.HistoryToken = null;
        _settings.Save();
        _reconfigure();

        Token = "";
        Error = null;
        Status = StatusLine();
    }

    [RelayCommand]
    private static void OpenLink(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No default browser: nothing to do.
        }
    }

    private string StatusLine()
    {
        IsSetUp = _sync.IsSetUp;
        if (!IsSetUp)
            return "Not set up: your listens are kept on this PC only.";
        if (_sync.SyncedAt is not { } at)
            return "Not synced yet.";

        var local = TimeZoneInfo.ConvertTime(at, _clock.LocalTimeZone);
        var today = TimeZoneInfo.ConvertTime(_clock.GetUtcNow(), _clock.LocalTimeZone).Date;
        return local.Date == today
            ? $"Last synced at {local.ToString("HH:mm", English)}."
            : $"Last synced on {local.ToString("MMM d", English)} at {local.ToString("HH:mm", English)}.";
    }
}
