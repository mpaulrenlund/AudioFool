using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using AudioFool.Core.History;
using AudioFool.Core.Library;
using AudioFool.Core.Models;
using AudioFool.Formatting;

namespace AudioFool.ViewModels;

/// <summary>What Listening History needs to know about the GitHub sync, and a way to run one.</summary>
public interface IHistorySync
{
    bool IsSetUp { get; }
    bool IsSyncing { get; }
    DateTimeOffset? SyncedAt { get; }

    /// <summary>The last sync's error, or null when it went through.</summary>
    string? Error { get; }

    /// <summary>Syncs now (or joins the sync running). Never throws.</summary>
    Task SyncAsync();
}

/// <summary>
/// Backs <see cref="ListeningHistoryWindow"/>: the chosen period's totals and top
/// artists, albums and songs, and the latest plays, all from AudioFool's own
/// record (<see cref="ListenLog"/>, since 2026-12-02; Last.fm before). Read-only.
/// Shows what is on this PC at once, then syncs and shows the phone's plays too
/// when they arrive.
/// </summary>
public sealed partial class ListeningHistoryViewModel : ObservableObject, IDisposable
{
    public const int TopCount = 10;
    public const int RecentCount = 20;

    public const string PhoneDevice = "phone";

    private const HistoryPeriod FirstPeriod = HistoryPeriod.YearToDate;

    private readonly ListenLog _log;
    private readonly IReadOnlyList<Track> _library;
    private readonly IHistorySync? _sync;
    private readonly TimeProvider _clock;
    private ListeningMatch _match = ListeningMatch.Empty;
    private IReadOnlyList<Listen> _listens = [];
    private HistoryPeriod _period = FirstPeriod;
    private bool _closed;

    /// <param name="library">What the rows are matched against: the ticked folders' songs.</param>
    /// <param name="sync">Null in ThemeLab; the main window's sync otherwise.</param>
    public ListeningHistoryViewModel(ListenLog log, IReadOnlyList<Track> library, IHistorySync? sync, TimeProvider? clock = null)
    {
        _log = log;
        _library = library;
        _sync = sync;
        _clock = clock ?? TimeProvider.System;

        Periods = [.. HistoryPeriods.All.Select(p => new PeriodChoice(this, p, p == FirstPeriod))];

        // The library's tracks by decade, moved here from Statistics (the user's
        // call, 2026-12-03): what is in the library, not what was played, so it
        // doesn't follow the period. A click narrows the library, as it did there.
        var decades = LibraryStatistics.DecadesOf(library);
        var busiest = decades.Count > 0 ? decades.Max(d => d.Count) : 1;
        Decades = [.. decades.Select(s => new ListeningRow(
            s.Label,
            $"{s.Count:N0} · {Display.Percent(s.Share)}",
            null,
            (double)s.Count / busiest,
            ListeningKind.Decade,
            null)
        {
            Filter = s.Filter,
        })];
    }

    /// <summary>TRACKS BY DECADE: the library's tracks, oldest decade first.</summary>
    public IReadOnlyList<ListeningRow> Decades { get; }

    public string Title => "Listening History";

    public IReadOnlyList<PeriodChoice> Periods { get; }

    /// <summary>True once the library is matched and the first period shown.</summary>
    [ObservableProperty]
    private bool _isLoaded;

    [ObservableProperty]
    private IReadOnlyList<StatTile> _tiles = [];

    [ObservableProperty]
    private IReadOnlyList<ListeningRow> _topArtists = [];

    [ObservableProperty]
    private IReadOnlyList<ListeningRow> _topAlbums = [];

    [ObservableProperty]
    private IReadOnlyList<ListeningRow> _topTracks = [];

    [ObservableProperty]
    private IReadOnlyList<ListeningRow> _recent = [];

    /// <summary>What the three top sections say when they have no rows.</summary>
    [ObservableProperty]
    private string _topEmptyText = "";

    public string RecentEmptyText => "Nothing played yet.";

    /// <summary>The line beside Close: whether and when the phone's plays were last fetched.</summary>
    [ObservableProperty]
    private string _syncText = "";

    /// <summary>The row the window was closed by clicking, if any.</summary>
    public ListeningRow? Chosen { get; set; }

    /// <summary>Shows what is here, then syncs and shows it again with whatever came in.</summary>
    public async Task LoadAsync()
    {
        _listens = _log.All();
        _match = await Task.Run(() => new ListeningMatch(_library));
        if (_closed)
            return;

        Show();
        IsLoaded = true;

        if (_sync is not { IsSetUp: true } sync)
        {
            SyncText = SyncLine();
            return;
        }

        SyncText = "Syncing with GitHub…";
        await sync.SyncAsync();
        if (_closed)
            return;

        _listens = _log.All();
        Show();
        SyncText = SyncLine();
    }

    internal void SelectPeriod(HistoryPeriod period)
    {
        if (period == _period)
            return;

        _period = period;
        if (IsLoaded)
            Show();
    }

    private void Show()
    {
        var now = _clock.GetUtcNow();
        var (from, to) = HistoryPeriods.Range(_period, now, _clock.LocalTimeZone);
        var summary = ListenStats.Summarize(_listens, from, to, TopCount);

        var t = summary.Totals;
        Tiles =
        [
            new($"{t.Plays:N0}", "Plays"),
            new($"{t.Minutes:N0}", "Minutes"),
            new($"{t.Artists:N0}", "Artists"),
            new($"{t.Albums:N0}", "Albums"),
            new($"{t.Songs:N0}", "Songs"),
        ];

        TopArtists = TopRows(summary.Artists, e => (ListeningKind.Artist, _match.Artist(e.Name)));
        TopAlbums = TopRows(summary.Albums, e => (ListeningKind.Album, _match.Album(e.Artist ?? "", e.Name)));
        TopTracks = TopRows(summary.Songs, e => (ListeningKind.Song, _match.Song(e.Artist ?? "", e.Name)));
        TopEmptyText = EmptyText(_period);

        Recent = [.. ListenStats.Recent(_listens, RecentCount).Select(l => MakeRecentRow(l, now))];
    }

    public static string EmptyText(HistoryPeriod period) => period switch
    {
        HistoryPeriod.LastWeek => "Nothing played in the last week.",
        HistoryPeriod.LastMonth => "Nothing played in the last month.",
        HistoryPeriod.LastThreeMonths => "Nothing played in the last 3 months.",
        HistoryPeriod.YearToDate => "Nothing played this year yet.",
        HistoryPeriod.LastYear => "Nothing played last year.",
        _ => "Nothing played yet.",
    };

    private string SyncLine()
    {
        if (_sync is not { IsSetUp: true } sync)
            return "Recorded on this PC only. To add the phone's plays, set up Settings › History Sync.";
        if (sync.Error is { } error)
            return $"Couldn't sync with GitHub. {error}";
        if (sync.SyncedAt is not { } at)
            return "Not synced with GitHub yet.";

        var ago = HistoryTime.Ago(at, _clock.GetUtcNow(), _clock.LocalTimeZone);
        return ago switch
        {
            "Just now" => "Synced with GitHub just now.",
            "Yesterday" => "Synced with GitHub yesterday.",
            _ when char.IsDigit(ago[0]) => $"Synced with GitHub {ago}.",
            _ => $"Synced with GitHub on {ago}.",
        };
    }

    private static IReadOnlyList<ListeningRow> TopRows(IReadOnlyList<HistoryEntry> entries, Func<HistoryEntry, (ListeningKind, Track?)> find)
    {
        var most = entries.Count > 0 ? Math.Max(1, entries.Max(e => e.Plays)) : 1;
        return [.. entries.Select(e =>
        {
            var (kind, track) = find(e);
            return new ListeningRow(e.Name, Figure(e), e.Artist, (double)e.Plays / most, kind, track);
        })];
    }

    /// <summary>"312 plays · 1,040 min".</summary>
    public static string Figure(HistoryEntry e) =>
        $"{(e.Plays == 1 ? "1 play" : $"{e.Plays:N0} plays")} · {e.Minutes:N0} min";

    private ListeningRow MakeRecentRow(Listen play, DateTimeOffset now)
    {
        var detail = play.Album.Length == 0 ? play.Artist : $"{play.Artist} · {play.Album}";
        if (play.Device == PhoneDevice)
            detail = detail.Length == 0 ? "Phone" : $"{detail} · Phone";

        var when = HistoryTime.Ago(play.StartedAt, now, _clock.LocalTimeZone);
        return new ListeningRow(play.Title, when, detail, null, ListeningKind.Song, _match.Song(play.Artist, play.Title));
    }

    public void Dispose() => _closed = true;
}

/// <summary>One word on the period switch. Choosing it asks the window's model for that period.</summary>
public sealed partial class PeriodChoice(ListeningHistoryViewModel owner, HistoryPeriod period, bool isSelected) : ObservableObject
{
    public HistoryPeriod Period { get; } = period;
    public string Label { get; } = HistoryPeriods.Label(period);

    [ObservableProperty]
    private bool _isSelected = isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
            owner.SelectPeriod(Period);
    }
}

public enum ListeningKind { Artist, Album, Song, Decade }

/// <summary>
/// One Listening History row: a top-list line with a bar, or a recent play
/// without one (<paramref name="fill"/> null). It can be clicked when the
/// library holds what it names.
/// </summary>
public sealed class ListeningRow
{
    public ListeningRow(string label, string value, string? detail, double? fill, ListeningKind kind, Track? target)
    {
        Label = label;
        Value = value;
        Detail = string.IsNullOrWhiteSpace(detail) ? null : detail;
        Kind = kind;
        Target = target;
        HasBar = fill is not null;

        var f = Math.Clamp(fill is { } x && double.IsFinite(x) ? x : 0, 0, 1);
        Fill = new GridLength(f, GridUnitType.Star);
        Rest = new GridLength(1 - f, GridUnitType.Star);
    }

    public string Label { get; }
    public string Value { get; }
    public string? Detail { get; }
    public bool HasBar { get; }
    public GridLength Fill { get; }
    public GridLength Rest { get; }

    public ListeningKind Kind { get; }

    /// <summary>The library's song this row leads to: one by the artist, one on the album, or the song itself.</summary>
    public Track? Target { get; }

    /// <summary>A decade row's tracks: a click narrows the library to them.</summary>
    public TrackFilter? Filter { get; init; }

    public bool IsClickable => Target is not null || Filter is not null;
}
