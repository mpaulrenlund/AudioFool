using System.Text.RegularExpressions;

namespace AudioFool.Core.YouTube;

// The comments on a song's YouTube video, last in the Genius window (2026-12-14, the
// user's request: as the phone's Genius screen has had since 2026-12-09, "the top 20
// highest rated Youtube comments from the official video of the song"). The video is
// the one Genius links for the song; the comments come from the YouTube Data API v3
// with the user's own key, typed in Settings › YouTube… and kept encrypted in
// settings.json. Ported from the phone's core/.../youtube/.

/// <summary>YouTube couldn't be asked, or answered with something other than comments.</summary>
public sealed class YouTubeException(string message, YouTubeProblem problem = YouTubeProblem.Other, Exception? inner = null)
    : Exception(message, inner)
{
    public YouTubeProblem Problem { get; } = problem;
}

/// <summary>What went wrong, where the window says it differently.</summary>
public enum YouTubeProblem
{
    /// <summary>Anything else: no network, an answer AudioFool can't read; worth trying again.</summary>
    Other,

    /// <summary>The key is wrong, or can't use the YouTube Data API: Settings › YouTube… is where to fix it.</summary>
    Key,

    /// <summary>The video's comments are turned off: nothing to try again.</summary>
    CommentsOff,

    /// <summary>YouTube has no video at Genius's link (taken down, made private).</summary>
    NoVideo,

    /// <summary>The key's free requests for the day are used up.</summary>
    Quota,
}

/// <summary>One top-level comment: who, when, how many likes, and its text. Replies aren't read.</summary>
public sealed record YouTubeComment(string Author, DateTimeOffset? Posted, long Likes, string Body);

public static partial class YouTubeVideo
{
    private static readonly HashSet<string> Hosts = new(StringComparer.Ordinal)
    {
        "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com", "youtu.be", "www.youtu.be",
    };

    private static readonly HashSet<string> IdPaths = new(StringComparer.Ordinal) { "embed", "shorts", "live", "v" };

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex IdShape();

    /// <summary>
    /// The video's id in a YouTube address: <c>watch?v=</c>, <c>youtu.be/</c>,
    /// <c>/embed/</c>, <c>/shorts/</c>, <c>/live/</c> or <c>/v/</c>; null for anything
    /// else (another site, a channel, a playlist).
    /// </summary>
    public static string? IdOf(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return null;
        if (uri.Scheme is not ("http" or "https"))
            return null;
        var host = uri.Host.ToLowerInvariant();
        if (!Hosts.Contains(host))
            return null;

        var path = uri.AbsolutePath.Trim('/').Split('/');
        string? id;
        if (host.EndsWith("youtu.be", StringComparison.Ordinal))
            id = path.FirstOrDefault();
        else if (path.FirstOrDefault() == "watch")
            id = uri.Query.TrimStart('?').Split('&').FirstOrDefault(p => p.StartsWith("v=", StringComparison.Ordinal))?[2..];
        else if (path.Length >= 2 && IdPaths.Contains(path[0]))
            id = path[1];
        else
            id = null;

        return id is not null && IdShape().IsMatch(id) ? id : null;
    }

    public static string WatchUrl(string id) => $"https://www.youtube.com/watch?v={id}";
}

public static partial class YouTubeKey
{
    [GeneratedRegex("^AIza[A-Za-z0-9_-]{35}$")]
    private static partial Regex Shape();

    /// <summary>
    /// Whether <paramref name="key"/> has the shape of a Google API key: "AIza" and 35
    /// more letters, digits, "-" or "_". Settings checks a pasted key by its shape
    /// before asking YouTube, so a placeholder or a stray character is caught at once.
    /// </summary>
    public static bool LooksRight(string? key) => key is not null && Shape().IsMatch(key);

    public const string WrongShape = "That isn't a YouTube key: a key starts with AIza and is 39 characters long.";
}

/// <summary>Which comments the window shows.</summary>
public static class YouTubeTop
{
    /// <summary>How many comments are shown: the user's "top 20".</summary>
    public const int Shown = 20;

    /// <summary>How many YouTube is asked for, in its "Top comments" order, to pick the most-liked from: one request's most.</summary>
    public const int Asked = 100;

    /// <summary>
    /// The <paramref name="count"/> most-liked of <paramref name="comments"/> (YouTube's
    /// top 100), most likes first. YouTube can't sort by likes itself; on a tie,
    /// YouTube's own order stands (the user's pick on the phone, 2026-12-09).
    /// </summary>
    public static IReadOnlyList<YouTubeComment> MostLiked(IEnumerable<YouTubeComment> comments, int count = Shown) =>
        [.. comments.OrderByDescending(c => c.Likes).Take(count)];
}
