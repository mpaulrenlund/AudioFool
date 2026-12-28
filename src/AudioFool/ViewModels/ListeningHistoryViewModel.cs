using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using AudioFool.Core.History;
using AudioFool.Core.Models;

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

    /// <summary>How many artists and tracks the SUMMARY card lists.</summary>
    public const int SummaryCount = 5;

    /// <summary>The SUMMARY cover's decode width: the card is about 330 px wide at 100%, so this stays sharp at 150%.</summary>
    public const int SummaryCoverWidth = 520;

    public const string PhoneDevice = "phone";

    /// <summary>The Shanling Q2 music player, whose plays its own app uploads.</summary>
    public const string Q2Device = "q2";

    private const HistoryPeriod FirstPeriod = HistoryPeriod.YearToDate;

    private readonly ListenLog _log;
    private readonly IReadOnlyList<Track> _library;
    private readonly IHistorySync? _sync;
    private readonly TimeProvider _clock;
    private readonly Func<Track, Task<BitmapSource?>>? _loadCover;
    private ListeningMatch _match = ListeningMatch.Empty;
    private string? _coverKey;
    private int _coverRequest;
    private IReadOnlyList<Listen> _listens = [];
    private HistoryPeriod _period = FirstPeriod;
    private int? _year;
    private bool _closed;

    /// <param name="library">What the rows are matched against: the ticked folders' songs.</param>
    /// <param name="sync">Null in ThemeLab; the main window's sync otherwise.</param>
    /// <param name="loadCover">A song's cover, for the SUMMARY card; null shows none.</param>
    public ListeningHistoryViewModel(ListenLog log, IReadOnlyList<Track> library, IHistorySync? sync, TimeProvider? clock = null,
        Func<Track, Task<BitmapSource?>>? loadCover = null)
    {
        _log = log;
        _library = library;
        _sync = sync;
        _clock = clock ?? TimeProvider.System;
        _loadCover = loadCover;

        Periods = [.. HistoryPeriods.All.Select(p => new PeriodChoice(this, p, p == FirstPeriod))];
    }

    public string Title => "Listening History";

    public IReadOnlyList<PeriodChoice> Periods { get; }

    /// <summary>The Year menu's years: those holding a play, newest first.</summary>
    [ObservableProperty]
    private IReadOnlyList<int> _years = [];

    /// <summary>The Year word: "Year", or the year chosen from its menu.</summary>
    [ObservableProperty]
    private string _yearLabel = YearWord;

    /// <summary>True while a year from the Year menu is shown, in place of a period word.</summary>
    [ObservableProperty]
    private bool _isYearChosen;

    public const string YearWord = "Year";

    /// <summary>The year shown, or null when a period word is.</summary>
    public int? ChosenYear => _year;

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

    /// <summary>The SUMMARY card's top five artists, by name.</summary>
    [ObservableProperty]
    private IReadOnlyList<SummaryLine> _summaryArtists = [];

    /// <summary>The SUMMARY card's top five tracks, by title alone.</summary>
    [ObservableProperty]
    private IReadOnlyList<SummaryLine> _summaryTracks = [];

    /// <summary>The period's minutes, as the Minutes tile.</summary>
    [ObservableProperty]
    private string _summaryMinutes = "";

    /// <summary>True when the period has a top artist, so the SUMMARY card shows.</summary>
    [ObservableProperty]
    private bool _hasSummary;

    /// <summary>A cover of the top artist's, or null (none found, or not loaded yet).</summary>
    [ObservableProperty]
    private BitmapSource? _summaryCover;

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
        Years = HistoryPeriods.Years(_listens, _clock.LocalTimeZone);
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
        Years = HistoryPeriods.Years(_listens, _clock.LocalTimeZone);
        Show();
        SyncText = SyncLine();
    }

    internal void SelectPeriod(HistoryPeriod period)
    {
        if (period == _period && _year is null)
            return;

        _period = period;
        _year = null;
        YearLabel = YearWord;
        IsYearChosen = false;
        if (IsLoaded)
            Show();
    }

    /// <summary>
    /// Shows one calendar year, from the Year menu (the user's request,
    /// 2026-12-14). The period words all go unchosen; choosing one again leaves the year.
    /// </summary>
    public void SelectYear(int year)
    {
        if (_year == year)
            return;

        _year = year;
        YearLabel = year.ToString(System.Globalization.CultureInfo.InvariantCulture);
        IsYearChosen = true;
        foreach (var choice in Periods)
            choice.IsSelected = false;
        if (IsLoaded)
            Show();
    }

    private void Show()
    {
        var now = _clock.GetUtcNow();
        var (from, to) = _year is { } year
            ? HistoryPeriods.YearRange(year, _clock.LocalTimeZone)
            : HistoryPeriods.Range(_period, now, _clock.LocalTimeZone);
        var summary = ListenStats.Summarize(_listens, from, to, TopCount);

        var t = summary.Totals;
        Tiles =
        [
            new($"{t.Minutes:N0}", "Minutes"),
            new($"{t.Plays:N0}", "Plays"),
            new($"{t.Artists:N0}", "Artists"),
            new($"{t.Albums:N0}", "Albums"),
            new($"{t.Songs:N0}", "Songs"),
        ];

        TopArtists = TopRows(summary.Artists, e => (ListeningKind.Artist, _match.Artist(e.Name)));
        TopAlbums = TopRows(summary.Albums, e => (ListeningKind.Album, _match.Album(e.Artist ?? "", e.Name)));
        TopTracks = TopRows(summary.Songs, e => (ListeningKind.Song, _match.Song(e.Artist ?? "", e.Name)));
        TopEmptyText = _year is { } y ? $"Nothing played in {y}." : EmptyText(_period);

        SummaryArtists = [.. summary.Artists.Take(SummaryCount).Select((e, i) => new SummaryLine(i + 1, e.Name))];
        SummaryTracks = [.. summary.Songs.Take(SummaryCount).Select((e, i) => new SummaryLine(i + 1, e.Name))];
        SummaryMinutes = $"{t.Minutes:N0}";
        HasSummary = summary.Artists.Count > 0;
        _ = ShowCoverAsync(CoverCandidates(summary));

        Recent =[.. ListenStats.Recent(_listens, RecentCount).Select(l => MakeRecentRow(l, now))];
    }

    /// <summary>
    /// Songs whose cover can stand for the top artist, best first: from their
    /// most-played albums in the period, then their most-played songs (a
    /// compilation's album artist differs), then any song of theirs the library holds.
    /// </summary>
    private IReadOnlyList<Track> CoverCandidates(HistorySummary summary)
    {
        if (summary.Artists.Count == 0)
            return [];

        var top = summary.Artists[0].Name;
        var key = ListeningMatch.Key(top);
        bool Theirs(HistoryEntry e) => ListeningMatch.Key(e.Artist ?? "") == key;

        IEnumerable<Track?> found =
        [
            .. summary.Albums.Where(Theirs).Select(e => _match.Album(e.Artist ?? "", e.Name)),
            .. summary.Songs.Where(Theirs).Select(e => _match.Song(e.Artist ?? "", e.Name)),
            _match.Artist(top),
        ];
        return [.. found.OfType<Track>().DistinctBy(t => t.FilePath, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The first of the candidates' covers that loads. A later period's request wins.</summary>
    private async Task ShowCoverAsync(IReadOnlyList<Track> candidates)
    {
        var key = candidates.Count > 0 ? candidates[0].FilePath : null;
        if (key == _coverKey)
            return;   // the same artist and album: keep what is shown or loading

        _coverKey = key;
        var request = ++_coverRequest;
        SummaryCover = null;
        if (_loadCover is null)
            return;

        foreach (var track in candidates)
        {
            BitmapSource? art;
            try
            {
                art = await _loadCover(track);
            }
            catch (Exception)
            {
                art = null;   // an unreadable file: try the next
            }

            if (_closed || request != _coverRequest)
                return;
            if (art is not null)
            {
                SummaryCover = art;
                return;
            }
        }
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
            return new ListeningRow(Name(e), Figure(e), null, (double)e.Plays / most, kind, track);
        })];
    }

    /// <summary>
    /// The row's one line: an artist's name, or "Album · Artist" and "Song · Artist"
    /// (the user's call, 2026-12-03: nothing under the bar, the dot as elsewhere).
    /// </summary>
    public static string Name(HistoryEntry e) =>
        string.IsNullOrWhiteSpace(e.Artist) ? e.Name : $"{e.Name} · {e.Artist}";

    /// <summary>"312 plays · 1,040 min".</summary>
    public static string Figure(HistoryEntry e) =>
        $"{(e.Plays == 1 ? "1 play" : $"{e.Plays:N0} plays")} · {e.Minutes:N0} min";

    private ListeningRow MakeRecentRow(Listen play, DateTimeOffset now)
    {
        var detail = play.Album.Length == 0 ? play.Artist : $"{play.Artist} · {play.Album}";
        var device = play.Device switch
        {
            PhoneDevice => "Phone",
            Q2Device => "Q2",
            _ => null,
        };
        if (device is not null)
            detail = detail.Length == 0 ? device : $"{detail} · {device}";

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

public enum ListeningKind { Artist, Album, Song }

/// <summary>One numbered line on the SUMMARY card: "1 ERRA".</summary>
public sealed record SummaryLine(int Rank, string Name)
{
    public string AccessibleName => $"{Rank} {Name}";
}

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

    public bool IsClickable => Target is not null;
}
