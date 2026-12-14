using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.Input;
using AudioFool.Core.History;
using AudioFool.Core.Playback;

namespace AudioFool.ViewModels;

/// <summary>
/// Listening History's own record (2026-12-02, replacing Last.fm): every listen
/// is written to the month files in <see cref="ListenLog.DefaultFolder"/>, and,
/// once a GitHub repository is set (Settings › History Sync…), synced with the
/// phone's through it: at start, after a play when the last sync is
/// <see cref="SyncEvery"/> old, when Listening History opens, and at close.
/// </summary>
public sealed partial class MainViewModel : IHistorySync
{
    public const string HistoryDevice = "desktop";

    private static readonly TimeSpan SyncEvery = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SyncAtCloseWait = TimeSpan.FromSeconds(3);

    private ListenLog _listens = null!;
    private ListenRecorder _recorder = null!;
    private ListenSync? _historySync;
    private Task _historySyncing = Task.CompletedTask;
    private DateTimeOffset _historySyncStarted;

    bool IHistorySync.IsSetUp => _historySync is not null;
    bool IHistorySync.IsSyncing => !_historySyncing.IsCompleted;
    DateTimeOffset? IHistorySync.SyncedAt => _historySyncedAt;
    string? IHistorySync.Error => _historySyncError;
    /// <summary>A sync of what is set now: one already running (perhaps with the token before) is let finish first.</summary>
    async Task IHistorySync.SyncAsync()
    {
        await _historySyncing;
        await SyncHistory();
    }

    private volatile string? _historySyncError;
    private DateTimeOffset? _historySyncedAt;

    private void StartListeningHistory()
    {
        _listens = ListenLog.Load(ListenLog.DefaultFolder, DateTime.UtcNow);
        _recorder = new ListenRecorder(_listens, HistoryDevice);
        _recorder.PlayRecorded += OnPlayRecorded;
        ConfigureHistorySync();
        SyncHistory();
    }

    /// <summary>Picks up the repository and token from settings; called again after History Sync saves them.</summary>
    private void ConfigureHistorySync()
    {
        _historySync = _settings is { HistoryRepo: { } repo, HistoryToken: { Length: > 0 } token } && GitHubContents.IsRepoName(repo)
            ? new ListenSync(_listens, new GitHubContents(repo, token), ListenSync.DefaultStatePath)
            : null;
        _historySyncError = null;
        _historySyncedAt = null;
    }

    private void OnPlayRecorded(object? sender, Listen e)
    {
        if (DateTimeOffset.UtcNow - _historySyncStarted >= SyncEvery)
            SyncHistory();
    }

    /// <summary>Starts a sync in the background, or returns the one running. Never throws.</summary>
    private Task SyncHistory()
    {
        if (_historySync is not { } sync || !_historySyncing.IsCompleted)
            return _historySyncing;

        _historySyncStarted = DateTimeOffset.UtcNow;
        return _historySyncing = Task.Run(async () =>
        {
            try
            {
                var result = await sync.SyncAsync(DateTimeOffset.UtcNow, CancellationToken.None);
                _historySyncError = null;
                _historySyncedAt = result.At;
            }
            catch (Exception ex) when (ex is GitHubException or IOException or UnauthorizedAccessException)
            {
                _historySyncError = ex.Message;
                PlaybackDiagnostics.Note($"history: sync failed: {ex.Message}");
            }
        });
    }

    /// <summary>Closing: the listen in progress is saved, then one last sync gets a few seconds.</summary>
    private void StopListeningHistory()
    {
        _recorder.PlayRecorded -= OnPlayRecorded;
        _recorder.Flush(TimeSpan.FromSeconds(2));

        if (_historySync is null)
            return;

        try
        {
            _historySyncing.Wait(SyncAtCloseWait);
            SyncHistory().Wait(SyncAtCloseWait);
        }
        catch (AggregateException)
        {
            // Logged inside; the next start syncs what's left.
        }
    }

    /// <summary>
    /// Ctrl+Y: plays and minutes, the desktop's and the phone's. Rows are matched
    /// against what Statistics counts (the ticked folders); a click on one the
    /// library holds goes to it once the window has closed.
    /// </summary>
    [RelayCommand]
    private void ShowListeningHistory()
    {
        if (Application.Current.MainWindow is not { } owner)
            return;

        using var history = new ListeningHistoryViewModel(_listens, _folderFilteredLibrary.AllTracks, this,
            loadCover: t => _artService.GetTrackArtAsync(t, ListeningHistoryViewModel.SummaryCoverWidth));
        if (new ListeningHistoryWindow(history, owner).ShowDialog() == true && history.Chosen is { Target: { } target } row)
            NavigateTo(target, row.Kind);
    }

    /// <summary>Settings › History Sync…: the GitHub repository and token.</summary>
    [RelayCommand]
    private void ShowHistorySync()
    {
        if (Application.Current.MainWindow is not { } owner)
            return;

        new HistorySyncWindow(new HistorySyncViewModel(_settings, this, ConfigureHistorySync), owner).ShowDialog();
    }

    /// <summary>
    /// Settings › YouTube…: the user's YouTube key for the Genius window's comments
    /// (2026-12-14). With the Genius window open, a key saved or removed here shows
    /// at once: its comments load, or the line about adding a key comes back.
    /// </summary>
    [RelayCommand]
    private void ShowYouTubeKey()
    {
        if (Application.Current.MainWindow is not { } owner)
            return;

        if (EditYouTubeKey(owner) && _geniusWindow is { } genius)
            _ = genius.RefreshYouTubeAsync();
    }

    /// <summary>Opens Settings › YouTube… over <paramref name="owner"/>; true when a key was saved or removed there.</summary>
    private bool EditYouTubeKey(Window owner)
    {
        var model = new YouTubeKeyViewModel(_settings, YouTube.Client);
        new YouTubeKeyWindow(model, owner).ShowDialog();
        return model.Changed;
    }
}
