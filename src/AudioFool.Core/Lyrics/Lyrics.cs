using System.Text.RegularExpressions;

namespace AudioFool.Core.Lyrics;

/// <summary>
/// One line of a song's lyrics. <see cref="StartMs"/> is when it is sung, in
/// timed lyrics; -1 in lyrics with no timing. An empty <see cref="Text"/> is a
/// break: between verses, or a timed pause (an instrumental passage), where no
/// line is lit.
/// </summary>
public sealed record LyricLine(long StartMs, string Text);

/// <summary>Where a song's lyrics came from, named under them in the Lyrics window.</summary>
public enum LyricsSource { LrcFile, Tags, LrcLib }

/// <summary>
/// A song's lyrics: <see cref="Synced"/> when each line carries the time it is
/// sung (LRC, an ID3v2 SYLT frame), the lines then in time order; otherwise the
/// lines as written. Ported from the phone's (its spec 5.5; the user's request,
/// 2026-11-30).
/// </summary>
public sealed record SongLyrics(IReadOnlyList<LyricLine> Lines, bool Synced, LyricsSource Source)
{
    /// <summary>
    /// The line being sung at <paramref name="positionMs"/>: the last one whose time
    /// has come, or -1 before the first (and always in lyrics with no timing). Lines
    /// share a time when an LRC line names several; the last of them is the one lit.
    /// </summary>
    public int LineAt(long positionMs)
    {
        if (!Synced)
            return -1;

        int lo = 0, hi = Lines.Count - 1, found = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) >>> 1;
            if (Lines[mid].StartMs <= positionMs)
            {
                found = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }
        return found;
    }
}

/// <summary>
/// Reads lyrics as LRC files, LRCLIB and most tag editors write them: each line
/// after one or more times, <c>[mm:ss.xx]</c>, and a few <c>[key:value]</c> lines
/// about the file. Text with no times at all is plain lyrics, kept as written.
/// <list type="bullet">
/// <item>Times: <c>[m:ss]</c>, <c>[mm:ss.x]</c>, <c>[mm:ss.xx]</c>, <c>[mm:ss.xxx]</c>,
/// and <c>[mm:ss:xx]</c> as some tools write the fraction; minutes may pass 59. A
/// line with several times is sung at each.</item>
/// <item><c>[offset:+500]</c> moves every line 500 ms earlier (LRC's sign: + is sooner).</item>
/// <item>Word times inside a line (<c>&lt;mm:ss.xx&gt;</c>, "enhanced" LRC) are left
/// out: lines are lit whole.</item>
/// <item><c>[ar:…]</c>, <c>[ti:…]</c>, <c>[al:…]</c>, <c>[by:…]</c>, <c>[length:…]</c>
/// and the like are left out; anything else in brackets ("[Chorus]") is a line.</item>
/// <item>A timed empty line is a pause; a line with no time in timed lyrics (a
/// credit) is left out.</item>
/// </list>
/// The phone's <c>Lrc</c>, with its tests.
/// </summary>
public static partial class Lrc
{
    [GeneratedRegex(@"\G\s*\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]")]
    private static partial Regex Time();

    [GeneratedRegex(@"<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>")]
    private static partial Regex WordTime();

    [GeneratedRegex(@"^\[offset:\s*([+-]?\d+)\s*\]$", RegexOptions.IgnoreCase)]
    private static partial Regex Offset();

    [GeneratedRegex(@"^\[(?:ar|al|ti|au|by|length|re|ve|tool|la|lang|id|#)\s*:.*\]$", RegexOptions.IgnoreCase)]
    private static partial Regex Info();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    /// <summary>The lyrics in <paramref name="text"/>, or null when it holds no words.</summary>
    public static SongLyrics? Parse(string text, LyricsSource source)
    {
        List<LyricLine> timed = [];
        List<string> plain = [];
        long offsetMs = 0;

        foreach (var raw in text.TrimStart('﻿').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = raw.Trim();
            if (Offset().Match(line) is { Success: true } o)
            {
                offsetMs = long.TryParse(o.Groups[1].Value, out var v) ? v : 0;
                continue;
            }
            if (Info().IsMatch(line))
                continue;

            List<long> times = [];
            var at = 0;
            for (var m = Time().Match(line, at); m.Success; m = Time().Match(line, at))
            {
                times.Add(Millis(m));
                at = m.Index + m.Length;
            }

            if (times.Count == 0)
            {
                plain.Add(line);
            }
            else
            {
                var words = Spaces().Replace(WordTime().Replace(line[at..], "").Trim(), " ");
                foreach (var t in times)
                    timed.Add(new LyricLine(t, words));
            }
        }

        if (timed.Any(l => l.Text.Length > 0))
        {
            var sorted = timed
                .Select(l => l with { StartMs = Math.Max(0, l.StartMs - offsetMs) })
                .OrderBy(l => l.StartMs) // stable: a shared time keeps the file's order
                .ToList();
            return new SongLyrics(Tidy(sorted), true, source);
        }

        var lines = Tidy([.. plain.Select(p => new LyricLine(-1, p))]);
        return lines.Count == 0 ? null : new SongLyrics(lines, false, source);
    }

    /// <summary>
    /// The first of <paramref name="texts"/> (each with where it came from) that is
    /// timed, or the first with any words when none is: a song's .lrc file, then its tags.
    /// </summary>
    public static SongLyrics? Pick(IEnumerable<(string Text, LyricsSource Source)> texts)
    {
        var parsed = texts.Select(t => Parse(t.Text, t.Source)).OfType<SongLyrics>().ToList();
        return parsed.FirstOrDefault(l => l.Synced) ?? parsed.FirstOrDefault();
    }

    /// <summary>"[01:02.5]" → 62,500 ms.</summary>
    private static long Millis(Match m)
    {
        var minutes = long.Parse(m.Groups[1].Value);
        var seconds = long.Parse(m.Groups[2].Value);
        var fraction = m.Groups[3].Value;
        var ms = fraction.Length == 0 ? 0 : long.Parse(fraction.PadRight(3, '0'));
        return (minutes * 60 + seconds) * 1000 + ms;
    }

    /// <summary>No break at the start or end, and never two together.</summary>
    private static List<LyricLine> Tidy(List<LyricLine> lines)
    {
        List<LyricLine> output = new(lines.Count);
        foreach (var line in lines)
        {
            if (line.Text.Length == 0 && (output.Count == 0 || output[^1].Text.Length == 0))
                continue;
            output.Add(line);
        }
        // A timed break at the end stays: it ends the last line, so nothing is lit through the outro.
        while (output.Count > 0 && output[^1].Text.Length == 0 && output[^1].StartMs < 0)
            output.RemoveAt(output.Count - 1);
        return output;
    }
}
