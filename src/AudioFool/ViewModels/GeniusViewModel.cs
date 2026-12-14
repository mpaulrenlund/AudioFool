using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using AudioFool.Core.Genius;
using AudioFool.Core.Models;
using AudioFool.Core.YouTube;

namespace AudioFool.ViewModels;

/// <summary>
/// Backs <see cref="GeniusWindow"/>: what Genius has on one library song, its
/// write-up, questions and answers, explanations of the lyrics, credits,
/// connections and comments, then the most-liked comments on the YouTube video
/// Genius links for it (2026-12-14). Read-only. The header is the library's own
/// song (its tags and cover); everything under it is the Genius page.
/// <para>
/// One window shows one song at a time: <see cref="ShowAsync"/> again switches
/// it to another, dropping whatever the last one was still waiting for.
/// </para>
/// </summary>
public sealed partial class GeniusViewModel : ObservableObject, IDisposable
{
    /// <summary>How many songs of one kind of connection are named before "and 7 more".</summary>
    public const int ConnectionsShown = 5;

    public const string LookingUp = "Looking up on Genius…";
    public const string NoMatch = "Genius has no page that matches this song.";

    /// <summary>
    /// <see cref="NoMatch"/> with the closest results listed under it: they're picks,
    /// which plain rows don't show at rest (UI/UX review, 2026-11-22).
    /// </summary>
    public const string NoMatchPick = NoMatch + " Click one of the closest below if it's the right one.";
    public const string NoTitle = "This song has no title to look up on Genius.";
    public const string EmptyPage = "Genius's page for this song has nothing on it yet.";

    // YOUTUBE COMMENTS' lines, the phone's wording (2026-12-09).
    public const string YouTubeNoKey = "Add a YouTube key in Settings to see the comments on this song's video.";
    public const string YouTubeLoading = "Loading YouTube comments…";
    public const string YouTubeNoComments = "The video has no comments yet.";
    public const string YouTubeFailed = "Couldn't load the YouTube comments.";

    private readonly GeniusLookup _lookup;
    private readonly Func<Track, Task<BitmapSource?>> _loadArt;
    private readonly YouTubeLookup? _youTube;
    private readonly Func<string?> _youTubeKey;
    private string? _videoId;
    private CancellationTokenSource _showing = new();
    private long? _songId;
    private int? _nextCommentPage;
    private int _commentTotal;
    private bool _loadingMore;

    /// <param name="loadArt">The library cover for a song, at the album header's size.</param>
    /// <param name="youTube">Asks YouTube for a video's comments; null shows no YouTube section.</param>
    /// <param name="youTubeKey">The user's YouTube key as saved now, null without one: read each time, so a key added meanwhile counts.</param>
    public GeniusViewModel(GeniusLookup lookup, Func<Track, Task<BitmapSource?>> loadArt,
        YouTubeLookup? youTube = null, Func<string?>? youTubeKey = null)
    {
        _lookup = lookup;
        _loadArt = loadArt;
        _youTube = youTube;
        _youTubeKey = youTubeKey ?? (() => null);
        Comments.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasComments));
    }

    /// <summary>The song the window is about.</summary>
    [ObservableProperty]
    private Track? _track;

    [ObservableProperty]
    private string _title = "Genius";

    [ObservableProperty]
    private string _songTitle = "";

    [ObservableProperty]
    private string _artist = "";

    /// <summary>"OK Computer · 1997", from the song's own tags.</summary>
    [ObservableProperty]
    private string? _detailLine;

    [ObservableProperty]
    private BitmapSource? _art;

    /// <summary>The Genius page's address once one is loaded; the header's link opens it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPage))]
    private string? _pageUrl;

    public bool HasPage => PageUrl is not null;

    /// <summary>The line in place of the page: looking it up, no match, or why it couldn't.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMessage))]
    private string? _message;

    public bool ShowsMessage => Message is not null;

    /// <summary>With no match, Genius's nearest results; choosing one loads it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuggestions))]
    private IReadOnlyList<GeniusChoice> _suggestions = [];

    public bool HasSuggestions => Suggestions.Count > 0;

    /// <summary>Parts of the page Genius didn't send this time, said in a line; null when nothing is missing.</summary>
    [ObservableProperty]
    private string? _missingText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAbout))]
    private string? _about;

    public bool HasAbout => About is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnswers))]
    private IReadOnlyList<GeniusEntry> _answers = [];

    public bool HasAnswers => Answers.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnnotations))]
    private IReadOnlyList<GeniusEntry> _annotations = [];

    public bool HasAnnotations => Annotations.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCredits))]
    private IReadOnlyList<GeniusCreditRow> _credits = [];

    public bool HasCredits => Credits.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConnections))]
    private IReadOnlyList<GeniusCreditRow> _connections = [];

    public bool HasConnections => Connections.Count > 0;

    /// <summary>The comments shown so far; "Show 50 more" adds the next page under them.</summary>
    public ObservableCollection<GeniusEntry> Comments { get; } = [];

    public bool HasComments => Comments.Count > 0;

    /// <summary>"34 comments", at the right of the section's header.</summary>
    [ObservableProperty]
    private string _commentCount = "";

    /// <summary>"Show 50 more" while Genius has more comments; null after the last.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMoreComments))]
    private string? _moreCommentsText;

    public bool HasMoreComments => MoreCommentsText is not null;

    /// <summary>
    /// The YouTube video Genius links for the song, as a watch address; null when it
    /// links none, and then there is no YOUTUBE COMMENTS section (YouTube isn't searched).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasYouTube))]
    private string? _youTubeUrl;

    public bool HasYouTube => YouTubeUrl is not null;

    /// <summary>The video's 20 most-liked comments, most likes first, drawn as Genius's.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasYouTubeComments))]
    private IReadOnlyList<GeniusEntry> _youTubeComments = [];

    public bool HasYouTubeComments => YouTubeComments.Count > 0;

    /// <summary>"Top 20" at the right of the header; "3 comments" with fewer; empty with none.</summary>
    [ObservableProperty]
    private string _youTubeCount = "";

    /// <summary>The line in the comments' place: no key, loading, none, or why not.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsYouTubeNote))]
    private string? _youTubeNote;

    public bool ShowsYouTubeNote => YouTubeNote is not null;

    /// <summary>Under <see cref="YouTubeNote"/> when loading failed: the reason.</summary>
    [ObservableProperty]
    private string? _youTubeNoteDetail;

    /// <summary>
    /// The link under the line: "Add a Key…" or "Change the Key…" (Settings › YouTube…),
    /// or "Try again"; null for none.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasYouTubeAction))]
    private string? _youTubeActionText;

    public bool HasYouTubeAction => YouTubeActionText is not null;

    /// <summary>Whether the link under the line opens Settings › YouTube… rather than trying again.</summary>
    public bool YouTubeActionOpensSettings { get; private set; }

    /// <summary>
    /// Looks the song up and fills the window: the page that is the song, or
    /// the nearest results when none is. Whatever the window showed before is
    /// cleared at once, and a lookup still running for it is dropped.
    /// </summary>
    public async Task ShowAsync(Track track)
    {
        var ct = Restart();

        Track = track;
        SongTitle = track.Title.Trim().Length > 0 ? track.Title.Trim() : Path.GetFileNameWithoutExtension(track.FilePath);
        Artist = (track.Artist.Trim().Length > 0 ? track.Artist : track.AlbumArtist).Trim();
        DetailLine = JoinDetails(track.Album, track.Year?.ToString());
        Title = $"{SongTitle} · Genius";
        ClearPage();
        Art = null;
        _ = ShowArtAsync(track, ct);

        if (track.Title.Trim().Length == 0)
        {
            Message = NoTitle;
            return;
        }

        Message = LookingUp;
        try
        {
            var find = await _lookup.FindAsync(track.Artist, track.AlbumArtist, track.Title, ct);
            if (ct.IsCancellationRequested)
                return;

            if (find.Match is { } match)
            {
                await LoadPageAsync(match.Id, ct);
                return;
            }

            Suggestions = [.. find.Suggestions.Select(h => new GeniusChoice(h))];
            Message = Suggestions.Count > 0 ? NoMatchPick : NoMatch;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (GeniusException ex) when (!ct.IsCancellationRequested)
        {
            Message = Failed(ex);
        }
    }

    /// <summary>One of the nearest results, chosen: its page fills the window under the same header.</summary>
    public async Task ChooseAsync(GeniusChoice choice)
    {
        var ct = Restart();
        ClearPage();
        Message = LookingUp;
        try
        {
            await LoadPageAsync(choice.Hit.Id, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (GeniusException ex) when (!ct.IsCancellationRequested)
        {
            Message = Failed(ex);
        }
    }

    /// <summary>The next page of comments, added under the ones shown.</summary>
    public async Task ShowMoreCommentsAsync()
    {
        if (_loadingMore || _songId is not { } id || _nextCommentPage is not { } next)
            return;

        var ct = _showing.Token;
        _loadingMore = true;
        try
        {
            var page = await _lookup.Client.GetCommentsAsync(id, next, ct);
            if (ct.IsCancellationRequested || _songId != id)
                return;

            foreach (var c in page.Comments)
                Comments.Add(CommentEntry(c));
            _nextCommentPage = page.Comments.Count > 0 ? page.NextPage : null;
            MoreCommentsText = MoreText();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (GeniusException) when (!ct.IsCancellationRequested)
        {
            MoreCommentsText = "Couldn't load more comments. Try again";
        }
        finally
        {
            _loadingMore = false;
        }
    }

    private async Task LoadPageAsync(long id, CancellationToken ct)
    {
        var result = await _lookup.LoadAsync(id, ct);
        if (ct.IsCancellationRequested)
            return;

        var page = result.Page;
        var song = page.Song;
        _songId = song.Id;
        PageUrl = song.Url.Length > 0 ? song.Url : null;
        About = song.About;
        Answers = [.. page.Answers.Select(a => new GeniusEntry(a.Question, a.Answer, null, false))];
        Annotations = [.. page.Annotations.Select(n => new GeniusEntry(n.Fragment, n.Body, n.Verified ? "Verified" : null, true))];
        Credits = [.. song.Credits.Select(c => new GeniusCreditRow(c.Label, string.Join(", ", c.Names)))];
        Connections = [.. song.Connections.Select(c => new GeniusCreditRow(c.Label, ConnectionText(c.Songs)))];

        Comments.Clear();
        foreach (var c in page.Comments.Comments)
            Comments.Add(CommentEntry(c));
        _commentTotal = Math.Max(page.Comments.Total, Comments.Count);
        _nextCommentPage = page.Comments.NextPage;
        CommentCount = _commentTotal == 1 ? "1 comment" : $"{_commentTotal:N0} comments";
        MoreCommentsText = MoreText();

        MissingText = result.Missing.Count == 0 ? null
            : $"Genius didn't send the {JoinNames(result.Missing)} this time. Open the song again to try once more.";
        Suggestions = [];

        var empty = About is null && Answers.Count == 0 && Annotations.Count == 0 && Credits.Count == 0
            && Connections.Count == 0 && Comments.Count == 0 && result.Missing.Count == 0;
        Message = empty ? EmptyPage : null;

        _videoId = YouTubeVideo.IdOf(song.YouTubeUrl);
        YouTubeUrl = _youTube is not null && _videoId is { } video ? YouTubeVideo.WatchUrl(video) : null;
        await LoadYouTubeAsync(ct);
    }

    /// <summary>
    /// Fetches the YouTube comments again for the song shown: after "Try again", or a
    /// key added, changed or removed in Settings › YouTube…. Nothing when the page
    /// links no video.
    /// </summary>
    public Task RefreshYouTubeAsync() => YouTubeUrl is null ? Task.CompletedTask : LoadYouTubeAsync(_showing.Token);

    private async Task LoadYouTubeAsync(CancellationToken ct)
    {
        if (_youTube is null || _videoId is not { } video || YouTubeUrl is null)
            return;

        YouTubeComments = [];
        YouTubeCount = "";
        if (_youTubeKey() is not { Length: > 0 } key)
        {
            ShowYouTubeNote(YouTubeNoKey, null, "Add a Key…", settings: true);
            return;
        }

        ShowYouTubeNote(YouTubeLoading, null, null, settings: false);
        try
        {
            var comments = await _youTube.MostLikedAsync(video, key, ct);
            if (ct.IsCancellationRequested || _videoId != video)
                return;

            if (comments.Count == 0)
            {
                ShowYouTubeNote(YouTubeNoComments, null, null, settings: false);
                return;
            }

            YouTubeComments = [.. comments.Select(YouTubeEntry)];
            YouTubeCount = comments.Count >= YouTubeTop.Shown ? $"Top {YouTubeTop.Shown}"
                : comments.Count == 1 ? "1 comment" : $"{comments.Count:N0} comments";
            ShowYouTubeNote(null, null, null, settings: false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (YouTubeException ex) when (!ct.IsCancellationRequested)
        {
            var why = $"{ex.Message.TrimEnd('.')}.";
            switch (ex.Problem)
            {
                case YouTubeProblem.Key:
                    ShowYouTubeNote(YouTubeFailed, why, "Change the Key…", settings: true);
                    break;
                case YouTubeProblem.CommentsOff or YouTubeProblem.NoVideo:
                    ShowYouTubeNote(why, null, null, settings: false);
                    break;
                default:
                    ShowYouTubeNote(YouTubeFailed, why, "Try again", settings: false);
                    break;
            }
        }
    }

    private void ShowYouTubeNote(string? note, string? detail, string? action, bool settings)
    {
        YouTubeActionOpensSettings = settings;
        YouTubeNote = note;
        YouTubeNoteDetail = detail;
        YouTubeActionText = action;
    }

    private async Task ShowArtAsync(Track track, CancellationToken ct)
    {
        try
        {
            var art = await _loadArt(track);
            if (!ct.IsCancellationRequested)
                Art = art;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or InvalidOperationException)
        {
        }
    }

    private CancellationToken Restart()
    {
        _showing.Cancel();
        _showing.Dispose();
        _showing = new CancellationTokenSource();
        _loadingMore = false;
        return _showing.Token;
    }

    private void ClearPage()
    {
        _songId = null;
        _nextCommentPage = null;
        _commentTotal = 0;
        PageUrl = null;
        Message = null;
        MissingText = null;
        Suggestions = [];
        About = null;
        Answers = [];
        Annotations = [];
        Credits = [];
        Connections = [];
        Comments.Clear();
        CommentCount = "";
        MoreCommentsText = null;
        _videoId = null;
        YouTubeUrl = null;
        YouTubeComments = [];
        YouTubeCount = "";
        ShowYouTubeNote(null, null, null, settings: false);
    }

    private string? MoreText()
    {
        if (_nextCommentPage is null)
            return null;
        var left = _commentTotal - Comments.Count;
        var next = left > 0 ? Math.Min(GeniusClient.CommentsPerPage, left) : GeniusClient.CommentsPerPage;
        return $"Show {next:N0} more";
    }

    internal static GeniusEntry CommentEntry(GeniusComment c)
    {
        var votes = c.Votes is 1 or -1 ? $"{c.Votes} vote" : $"{c.Votes:N0} votes";
        var figure = c.Posted is { } at
            ? $"{at.ToLocalTime().ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture)} · {votes}"
            : votes;
        return new GeniusEntry(c.Author, c.Body, figure, false);
    }

    /// <summary>A YouTube comment as Genius's are drawn: the author, "Mar 7, 2017 · 41,203 likes", the text.</summary>
    internal static GeniusEntry YouTubeEntry(YouTubeComment c)
    {
        var likes = c.Likes == 1 ? "1 like" : $"{c.Likes:N0} likes";
        var figure = c.Posted is { } at
            ? $"{at.ToLocalTime().ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture)} · {likes}"
            : likes;
        return new GeniusEntry(c.Author, c.Body, figure, false);
    }

    /// <summary>One song per line, "Title · Artist", the first five, then "and 7 more".</summary>
    internal static string ConnectionText(IReadOnlyList<GeniusHit> songs)
    {
        var lines = songs.Take(ConnectionsShown).Select(s => s.Artist.Length > 0 ? $"{s.Title} · {s.Artist}" : s.Title).ToList();
        if (songs.Count > ConnectionsShown)
            lines.Add($"and {songs.Count - ConnectionsShown:N0} more");
        return string.Join("\n", lines);
    }

    private static string? JoinDetails(params string?[] parts)
    {
        var kept = parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()).ToList();
        return kept.Count == 0 ? null : string.Join(" · ", kept);
    }

    private static string JoinNames(IReadOnlyList<string> names) => names.Count switch
    {
        1 => names[0],
        2 => $"{names[0]} or the {names[1]}",
        _ => string.Join(", the ", names.Take(names.Count - 1)) + $" or the {names[^1]}",
    };

    private static string Failed(GeniusException ex) => $"Couldn't load the Genius page. {ex.Message.TrimEnd('.')}.";

    public void Dispose()
    {
        _showing.Cancel();
        _showing.Dispose();
    }
}

/// <summary>
/// A question and its answer, an explanation under the lyric line it explains
/// (<see cref="IsQuote"/>), or a comment under its author. <see cref="Figure"/>
/// is the right-hand note: "Verified", or a comment's date and votes.
/// </summary>
public sealed record GeniusEntry(string Heading, string Body, string? Figure, bool IsQuote);

/// <summary>A credit or connection line: the label, then who or what (several lines for connections).</summary>
public sealed record GeniusCreditRow(string Label, string Value);

/// <summary>One of the nearest results offered when nothing matched.</summary>
public sealed class GeniusChoice(GeniusHit hit)
{
    public GeniusHit Hit { get; } = hit;
    public string Label => Hit.Title;
    public string Detail => Hit.Artist;
}
