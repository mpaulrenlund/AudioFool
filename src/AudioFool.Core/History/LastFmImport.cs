using System.Globalization;
using System.Text;
using AudioFool.Core.Models;

namespace AudioFool.Core.History;

/// <summary>One line of a Last.fm export: when the scrobble started (Unix seconds) and what it was.</summary>
public sealed record ScrobbleRow(long Uts, string Artist, string Album, string Track);

/// <summary>
/// Brings the user's Last.fm history into the record (2026-12-02, the user's
/// request: "is there anyway to bring back or import that historical data?"),
/// from the CSV that lastfm-to-csv makes: <c>uts,utc_time,artist,artist_mbid,
/// album,album_mbid,track,track_mbid</c>, one quoted row per scrobble.
/// <para>
/// Each scrobble becomes a listen of device <see cref="Device"/>, so the imported
/// months are files of their own (<c>lastfm-2026-11.json</c>) that sync like
/// the others. Last.fm kept no listening time, so the time heard is the song's
/// length in the library, or the library's average song length when the
/// library doesn't hold it (the user's call): every scrobble is a play, and the
/// minutes are an estimate. A scrobble AudioFool itself recorded (the same song,
/// started within <see cref="SameListenWindow"/>) is left out, so nothing is
/// counted twice and importing a newer export again only adds what is new.
/// Scrobbles sharing a second (1,005 pairs in the user's export) are set a
/// millisecond apart, so none is lost.
/// </para>
/// </summary>
public static class LastFmImport
{
    public const string Device = "lastfm";

    public static readonly TimeSpan SameListenWindow = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The rows of an export. Columns are found by the header's names, so their
    /// order doesn't matter. Rows without a time, an artist or a title are skipped.
    /// Throws <see cref="FormatException"/> when the header lacks one of
    /// <c>uts</c>, <c>artist</c>, <c>album</c> or <c>track</c>.
    /// </summary>
    public static IReadOnlyList<ScrobbleRow> ParseCsv(string text)
    {
        var records = Records(text).ToList();
        if (records.Count == 0)
            return [];

        var header = records[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Column(string name) => header.IndexOf(name) is var i and >= 0
            ? i
            : throw new FormatException($"The file has no \"{name}\" column: is it a Last.fm export?");
        var (uts, artist, album, track) = (Column("uts"), Column("artist"), Column("album"), Column("track"));

        var rows = new List<ScrobbleRow>(records.Count);
        foreach (var r in records.Skip(1))
        {
            string Field(int i) => i < r.Count ? r[i].Trim() : "";
            if (!long.TryParse(Field(uts), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) || seconds <= 0)
                continue;
            if (Field(artist).Length == 0 || Field(track).Length == 0)
                continue;

            rows.Add(new ScrobbleRow(seconds, Field(artist), Field(album), Field(track)));
        }
        return rows;
    }

    /// <summary>
    /// The scrobbles as listens, leaving out any that <paramref name="own"/>
    /// already holds. <paramref name="library"/> gives each song's length.
    /// </summary>
    public static IReadOnlyList<Listen> ToListens(IEnumerable<ScrobbleRow> rows, IReadOnlyList<Track> library, IEnumerable<Listen> own)
    {
        var match = new ListeningMatch(library);
        var lengths = library.Where(t => t.Duration > TimeSpan.Zero).Select(t => t.Duration.TotalMilliseconds).ToList();
        var averageMs = lengths.Count > 0 ? (long)lengths.Average() : 240_000;

        var recorded = own
            .Where(l => l.Device != Device)
            .GroupBy(l => SongKey(l.Artist, l.Title))
            .ToDictionary(g => g.Key, g => g.Select(l => l.At).Order().ToList());
        var window = (long)SameListenWindow.TotalMilliseconds;

        // Last.fm can give several scrobbles one second (a batch sent at once):
        // each gets its own millisecond, in a fixed order, so every one is a
        // listen of its own and a later import gives the same times.
        var ordered = rows
            .Select((r, index) => (Row: r, Index: index))
            .GroupBy(x => x.Row.Uts)
            .SelectMany(g => g
                .OrderBy(x => SongKey(x.Row.Artist, x.Row.Track), StringComparer.Ordinal)
                .ThenBy(x => x.Row.Album, StringComparer.Ordinal)
                .Select((x, i) => (x.Row, x.Index, At: x.Row.Uts * 1000 + i)))
            .OrderBy(x => x.Index)
            .Select(x => (x.Row, x.At));

        var listens = new List<Listen>();
        foreach (var (row, at) in ordered)
        {
            if (recorded.TryGetValue(SongKey(row.Artist, row.Track), out var times)
                && times.Any(t => Math.Abs(t - at) <= window))
                continue;

            var length = match.Song(row.Artist, row.Track)?.Duration is { } d && d > TimeSpan.Zero
                ? (long)d.TotalMilliseconds
                : averageMs;

            listens.Add(new Listen
            {
                At = at,
                Device = Device,
                Title = row.Track,
                Artist = row.Artist,
                Album = row.Album,
                LengthMs = length,
                HeardMs = length,
            });
        }
        return listens;
    }

    private static string SongKey(string artist, string title) => $"{ListeningMatch.Key(artist)}\n{ListeningMatch.Key(title)}";

    /// <summary>CSV records: commas between fields, quoted fields with "" for a quote, line breaks inside quotes kept.</summary>
    private static IEnumerable<List<string>> Records(string text)
    {
        var record = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var any = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(c);
                }
                continue;
            }

            switch (c)
            {
                case '"':
                    quoted = true;
                    any = true;
                    break;
                case ',':
                    record.Add(field.ToString());
                    field.Clear();
                    any = true;
                    break;
                case '\r':
                    break;
                case '\n':
                    record.Add(field.ToString());
                    field.Clear();
                    if (any || record.Count > 1 || record[0].Length > 0)
                        yield return record;
                    record = [];
                    any = false;
                    break;
                case '﻿' when i == 0:
                    break;
                default:
                    field.Append(c);
                    any = true;
                    break;
            }
        }

        if (any || field.Length > 0)
        {
            record.Add(field.ToString());
            yield return record;
        }
    }
}
