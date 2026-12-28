using System.Text.Json.Serialization;
using AudioFool.Core.Models;

namespace AudioFool.Core.History;

/// <summary>
/// One stretch of listening to one song, on one device: the record Listening
/// History is built from (the user's own replacement for Last.fm, 2026-12-02).
/// <para>
/// Also the shape of the month files both apps write and sync, so the JSON names
/// are a format shared with AudioFool-Android: renaming one breaks the other app.
/// The format is written down in <c>docs/listening-history.md</c>.
/// </para>
/// </summary>
public sealed record Listen
{
    /// <summary>When the song started, in Unix milliseconds (UTC). With <see cref="Device"/>, what makes a listen unique.</summary>
    public long At { get; init; }

    /// <summary>"desktop", "phone" or "q2" (the Shanling Q2 player); "lastfm" or "spotify" for an imported listen.</summary>
    public string Device { get; init; } = "";

    public string Title { get; init; } = "";

    /// <summary>The track artist, or the album artist when the track has none.</summary>
    public string Artist { get; init; } = "";

    public string Album { get; init; } = "";
    public string AlbumArtist { get; init; } = "";

    /// <summary>The song's length; 0 when unknown.</summary>
    public long LengthMs { get; init; }

    /// <summary>The time actually heard: seeks and pauses add nothing.</summary>
    public long HeardMs { get; init; }

    [JsonIgnore]
    public DateTimeOffset StartedAt => DateTimeOffset.FromUnixTimeMilliseconds(At);

    /// <summary>Counts as a play (a "scrobble"): <see cref="ListenRules"/>.</summary>
    [JsonIgnore]
    public bool IsPlay => ListenRules.IsPlay(HeardMs, LengthMs);

    [JsonIgnore]
    public string Key => $"{Device}\n{At}";

    /// <summary>
    /// The listen as a track describes it. A song with no title tag goes by its
    /// file name, so its minutes still count.
    /// </summary>
    public static Listen From(Track track, string device, DateTimeOffset startedAt, TimeSpan length, long heardMs)
    {
        var title = track.Title.Trim();
        if (title.Length == 0)
            title = Path.GetFileNameWithoutExtension(track.FilePath);

        return new Listen
        {
            At = startedAt.ToUnixTimeMilliseconds(),
            Device = device,
            Title = title,
            Artist = string.IsNullOrWhiteSpace(track.Artist) ? track.AlbumArtist.Trim() : track.Artist.Trim(),
            Album = track.Album.Trim(),
            AlbumArtist = track.AlbumArtist.Trim(),
            LengthMs = length > TimeSpan.Zero ? (long)length.TotalMilliseconds : 0,
            HeardMs = heardMs,
        };
    }
}

/// <summary>
/// When a listen counts as a play (the user's rule, 2026-12-02): a minute heard.
/// A song shorter than that counts when heard to the end, give or take the last
/// two seconds (the position is read four times a second, and a gapless
/// hand-over skips a tick or two), and never for less than half of it.
/// </summary>
public static class ListenRules
{
    public const long PlayMs = 60_000;
    public const long EndSlackMs = 2_000;

    /// <summary>A listen shorter than this is not recorded at all.</summary>
    public const long MinimumRecordedMs = 1_000;

    public static long PlayThresholdMs(long lengthMs) =>
        lengthMs > 0 && lengthMs - EndSlackMs < PlayMs
            ? Math.Max(lengthMs - EndSlackMs, lengthMs / 2)
            : PlayMs;

    public static bool IsPlay(long heardMs, long lengthMs) => heardMs >= PlayThresholdMs(lengthMs);
}
