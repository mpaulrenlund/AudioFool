using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using AudioFool.Core.Lyrics;
using AudioFool.Core.Models;
using AudioFool.Core.Playback;

namespace AudioFool.ViewModels;

/// <summary>Where a line stands against the song playing: drawn in its own colour (spec, <i>The Lyrics window</i>).</summary>
public enum LyricState
{
    /// <summary>Not sung yet, or the song isn't the one playing: <c>text.secondary</c>.</summary>
    Coming,

    /// <summary>Sung already: <c>text.muted</c>.</summary>
    Sung,

    /// <summary>Being sung: the seekbar's colour, a little larger.</summary>
    Current,

    /// <summary>Lyrics with no timing: <c>text.primary</c>, never lit.</summary>
    Plain,
}

/// <summary>One line in the Lyrics window. An empty one is a break between verses, or a timed pause.</summary>
public sealed partial class LyricRow(LyricLine line, bool timed) : ObservableObject
{
    public string Text { get; } = line.Text;

    public long StartMs { get; } = line.StartMs;

    public bool IsBreak => Text.Length == 0;

    /// <summary>A timed line with words: a click jumps the song there.</summary>
    public bool IsTimedWords => timed && !IsBreak;

    public bool IsPlainWords => !timed && !IsBreak;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCurrent))]
    private LyricState _state = timed ? LyricState.Coming : LyricState.Plain;

    public bool IsCurrent => State == LyricState.Current;
}

/// <summary>
/// Backs <see cref="LyricsWindow"/>: one library song's lyrics, from its own
/// files first (a .lrc beside it, then its tags) and LRCLIB when they have none,
/// as the phone's Lyrics screen (the user's request, 2026-11-30). Read-only:
/// nothing is written to the music, its folder or the library cache.
/// <para>
/// The window stays on the song it was opened for (the user's call, 2026-11-30:
/// right-click a song → Lyrics…); its lines are lit only while that song is the
/// one playing (<see cref="Follow"/>). <see cref="ShowAsync"/> again switches it
/// to another song, as the Genius window does.
/// </para>
/// </summary>
public sealed partial class LyricsViewModel : ObservableObject, IDisposable
{
    public const string Looking = "Looking for lyrics…";
    public const string NoneFound = "No lyrics found for this song.";
    public const string InstrumentalNote = "LRCLIB lists this song as an instrumental.";
    public const string FailedNote = "Couldn't look up the lyrics.";

    private readonly OnlineLyrics _online;
    private readonly Func<Track, Task<BitmapSource?>> _loadArt;
    private CancellationTokenSource _showing = new();
    private SongLyrics? _lyrics;

    /// <param name="loadArt">The library cover for a song, at the album header's size.</param>
    public LyricsViewModel(OnlineLyrics online, Func<Track, Task<BitmapSource?>> loadArt)
    {
        _online = online;
        _loadArt = loadArt;
    }

    /// <summary>The song the window is about.</summary>
    [ObservableProperty]
    private Track? _track;

    [ObservableProperty]
    private string _title = "Lyrics";

    [ObservableProperty]
    private string _songTitle = "";

    [ObservableProperty]
    private string _artist = "";

    /// <summary>"OK Computer · 1997", from the song's own tags.</summary>
    [ObservableProperty]
    private string? _detailLine;

    [ObservableProperty]
    private BitmapSource? _art;

    /// <summary>The line in place of the lyrics: looking, none, or that the lookup failed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMessage))]
    private string? _message;

    public bool ShowsMessage => Message is not null;

    /// <summary>Why the lookup failed, under <see cref="Message"/>; null otherwise.</summary>
    [ObservableProperty]
    private string? _messageDetail;

    /// <summary>True after a failed lookup: "Try again" shows.</summary>
    [ObservableProperty]
    private bool _canRetry;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLines))]
    private IReadOnlyList<LyricRow> _lines = [];

    public bool HasLines => Lines.Count > 0;

    /// <summary>Under the lyrics: where they came from, and whether they are timed.</summary>
    [ObservableProperty]
    private string? _sourceText;

    /// <summary>The line lit, or -1. The window keeps it in view.</summary>
    [ObservableProperty]
    private int _currentIndex = -1;

    /// <summary>
    /// Looks the song up and fills the window. Whatever it showed before is cleared
    /// at once, and a lookup still running for it is dropped.
    /// </summary>
    public async Task ShowAsync(Track track)
    {
        var ct = Restart();

        Track = track;
        SongTitle = track.Title.Trim().Length > 0 ? track.Title.Trim() : Path.GetFileNameWithoutExtension(track.FilePath);
        Artist = (track.Artist.Trim().Length > 0 ? track.Artist : track.AlbumArtist).Trim();
        DetailLine = string.Join(" · ", new[] { track.Album, track.Year?.ToString() }
            .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim())) is { Length: > 0 } d ? d : null;
        Title = $"{SongTitle} · Lyrics";
        Art = null;
        _ = ShowArtAsync(track, ct);
        await LookUpAsync(track, ct);
    }

    /// <summary>"Try again" after a failure: the lookup again.</summary>
    public async Task RetryAsync()
    {
        if (Track is { } track && CanRetry)
            await LookUpAsync(track, Restart());
    }

    private async Task LookUpAsync(Track track, CancellationToken ct)
    {
        SetLyrics(null);
        SetMessage(Looking);
        try
        {
            var local = await Task.Run(() => LocalLyrics.Read(track.FilePath), ct);
            if (ct.IsCancellationRequested)
                return;
            if (local is not null)
            {
                SetLyrics(local);
                return;
            }

            var found = await _online.FindAsync(track.Artist, track.AlbumArtist, track.Title, track.Album,
                (long)track.Duration.TotalMilliseconds, ct);
            if (ct.IsCancellationRequested)
                return;

            if (found.Lyrics is { } online)
                SetLyrics(online);
            else
                SetMessage(found.Instrumental ? InstrumentalNote : NoneFound);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (LyricsException ex) when (!ct.IsCancellationRequested)
        {
            SetMessage(FailedNote, ex.Message, retry: true);
        }
    }

    private void SetMessage(string? text, string? detail = null, bool retry = false)
    {
        Message = text;
        MessageDetail = detail;
        CanRetry = retry;
    }

    private void SetLyrics(SongLyrics? lyrics)
    {
        _lyrics = lyrics;
        CurrentIndex = -1;
        Lines = lyrics is null ? [] : [.. lyrics.Lines.Select(l => new LyricRow(l, lyrics.Synced))];
        SourceText = lyrics is null ? null : SourceLine(lyrics);
        if (lyrics is not null)
            SetMessage(null);
    }

    /// <summary>Under the lyrics: "Timed lyrics from LRCLIB", "Lyrics from the song's tags, without timing".</summary>
    public static string SourceLine(SongLyrics lyrics)
    {
        var from = lyrics.Source switch
        {
            LyricsSource.LrcFile => "the song's .lrc file",
            LyricsSource.Tags => "the song's tags",
            _ => "LRCLIB",
        };
        return lyrics.Synced ? $"Timed lyrics from {from}" : $"Lyrics from {from}, without timing";
    }

    /// <summary>
    /// What the speakers are playing, from the window's tick: lights the line being
    /// sung while it is this song, and none when another song (or nothing) plays.
    /// </summary>
    public void Follow(HeardPoint heard)
    {
        if (_lyrics is not { Synced: true } lyrics)
            return;

        var reached = IsThisSong(heard.Track) ? lyrics.LineAt((long)heard.Position.TotalMilliseconds) : -1;
        // Nothing is lit through a timed pause.
        var index = reached >= 0 && !Lines[reached].IsBreak ? reached : -1;

        for (var i = 0; i < Lines.Count; i++)
        {
            Lines[i].State = i == index ? LyricState.Current
                : i <= reached ? LyricState.Sung
                : LyricState.Coming;
        }
        CurrentIndex = index;
    }

    /// <summary>True when <paramref name="track"/> is the window's song, the same file.</summary>
    public bool IsThisSong(Track? track) =>
        track is not null && Track is { } mine && string.Equals(track.FilePath, mine.FilePath, StringComparison.OrdinalIgnoreCase);

    private async Task ShowArtAsync(Track track, CancellationToken ct)
    {
        var art = await _loadArt(track);
        if (!ct.IsCancellationRequested)
            Art = art;
    }

    private CancellationToken Restart()
    {
        _showing.Cancel();
        _showing.Dispose();
        _showing = new CancellationTokenSource();
        return _showing.Token;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _showing.Cancel();
        _showing.Dispose();
    }

    private bool _disposed;
}
