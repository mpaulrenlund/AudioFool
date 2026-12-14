using System.Globalization;
using System.Text.Json;
using AudioFool.Core.Models;

namespace AudioFool.Core.History;

/// <summary>One song stream of a Spotify export: when it ended, how long it played, and what it was.</summary>
public sealed record SpotifyStream(DateTimeOffset EndedAt, long MsPlayed, string Artist, string Album, string Track);

/// <summary>
/// Brings the user's Spotify history into the record (2026-12-14, the user's
/// request: "for historical purposes, is it possible to import this data"), from
/// Spotify's Extended Streaming History: <c>Streaming_History_Audio_*.json</c>,
/// each an array of streams with <c>ts</c> (when the stream ended, UTC),
/// <c>ms_played</c> and the song's <c>master_metadata_*</c> names.
/// <para>
/// Each stream becomes a listen of device <see cref="Device"/>, filed in month
/// files of its own (<c>spotify-2023-05.json</c>) that sync like the others.
/// Unlike Last.fm, Spotify kept the time heard, so a stream is a listen under the
/// app's own rules: <c>heardMs</c> is <c>ms_played</c>, a play needs a minute,
/// and under a second isn't recorded. The length is the library's when it holds
/// the song, else unknown (0). Podcasts, audiobooks and videos have no song name
/// and are left out, and of the export only the song's names, times and
/// <c>ms_played</c> are read (it also holds IP addresses and devices).
/// </para>
/// <para>
/// A stream the record already holds from another device (the same song,
/// started within <see cref="SameListenWindow"/>) is left out: Spotify was
/// scrobbling to Last.fm from December 2025, so those plays are already in as
/// <c>lastfm</c> listens (the user's call, 2026-12-14, keep those and skip
/// Spotify's). Importing the same export again gives the same listens.
/// </para>
/// </summary>
public static class SpotifyImport
{
    public const string Device = "spotify";

    public static TimeSpan SameListenWindow => LastFmImport.SameListenWindow;

    /// <summary>
    /// The song streams of one export file. Streams without a song name
    /// (podcasts, audiobooks), a time or an artist are skipped. Throws
    /// <see cref="FormatException"/> when the file isn't an array of streams.
    /// </summary>
    public static IReadOnlyList<SpotifyStream> ParseJson(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException e)
        {
            throw new FormatException($"The file isn't JSON: {e.Message}", e);
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                throw new FormatException("The file isn't a list of streams: is it Spotify's Streaming_History_Audio file?");

            var streams = new List<SpotifyStream>(doc.RootElement.GetArrayLength());
            foreach (var row in doc.RootElement.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object)
                    continue;

                var track = Text(row, "master_metadata_track_name");
                var artist = Text(row, "master_metadata_album_artist_name");
                if (track.Length == 0 || artist.Length == 0)
                    continue;
                if (!DateTimeOffset.TryParse(Text(row, "ts"), CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var ended))
                    continue;
                if (!row.TryGetProperty("ms_played", out var ms) || !ms.TryGetInt64(out var played) || played < 0)
                    continue;

                streams.Add(new SpotifyStream(ended, played, artist, Text(row, "master_metadata_album_album_name"), track));
            }
            return streams;
        }
    }

    /// <summary>
    /// The streams as listens, leaving out those under a second and any that
    /// <paramref name="own"/> already holds from another device.
    /// <paramref name="library"/> gives each song's length.
    /// </summary>
    public static IReadOnlyList<Listen> ToListens(IEnumerable<SpotifyStream> streams, IReadOnlyList<Track> library, IEnumerable<Listen> own)
    {
        var match = new ListeningMatch(library);
        var recorded = own
            .Where(l => l.Device != Device)
            .GroupBy(l => SongKey(l.Artist, l.Title))
            .ToDictionary(g => g.Key, g => g.Select(l => l.At).ToList());
        var window = (long)SameListenWindow.TotalMilliseconds;

        // The start is the end less the time played. Two streams can land on one
        // millisecond (a song skipped at once, from a second-precise end): the
        // later in a fixed order moves on a millisecond, so each is a listen of
        // its own and a later import gives the same times.
        var ordered = streams
            .Where(s => s.MsPlayed >= ListenRules.MinimumRecordedMs)
            .Select(s => (Stream: s, Start: s.EndedAt.ToUnixTimeMilliseconds() - s.MsPlayed))
            .OrderBy(x => x.Start)
            .ThenBy(x => SongKey(x.Stream.Artist, x.Stream.Track), StringComparer.Ordinal)
            .ThenBy(x => x.Stream.Album, StringComparer.Ordinal)
            .ThenBy(x => x.Stream.MsPlayed);

        var taken = new HashSet<long>();
        var listens = new List<Listen>();
        foreach (var (stream, start) in ordered)
        {
            var at = start;
            while (!taken.Add(at))
                at++;

            if (recorded.TryGetValue(SongKey(stream.Artist, stream.Track), out var times)
                && times.Any(t => Math.Abs(t - start) <= window))
                continue;

            var length = match.Song(stream.Artist, stream.Track)?.Duration is { } d && d > TimeSpan.Zero
                ? (long)d.TotalMilliseconds
                : 0;

            listens.Add(new Listen
            {
                At = at,
                Device = Device,
                Title = stream.Track,
                Artist = stream.Artist,
                Album = stream.Album,
                LengthMs = length,
                HeardMs = stream.MsPlayed,
            });
        }
        return listens;
    }

    private static string Text(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim()
            : "";

    private static string SongKey(string artist, string title) => $"{ListeningMatch.Key(artist)}\n{ListeningMatch.Key(title)}";
}
