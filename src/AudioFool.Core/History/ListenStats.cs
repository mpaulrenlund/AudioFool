using System.Globalization;

namespace AudioFool.Core.History;

/// <summary>The periods Listening History offers (the user's list, 2026-12-02).</summary>
public enum HistoryPeriod { LastWeek, LastMonth, LastThreeMonths, YearToDate, LastYear, AllTime }

public static class HistoryPeriods
{
    public static IReadOnlyList<HistoryPeriod> All { get; } = Enum.GetValues<HistoryPeriod>();

    public static string Label(HistoryPeriod period) => period switch
    {
        HistoryPeriod.LastWeek => "Last Week",
        HistoryPeriod.LastMonth => "Last Month",
        HistoryPeriod.LastThreeMonths => "Last 3 Months",
        HistoryPeriod.YearToDate => "Year to Date",
        HistoryPeriod.LastYear => "Last Year",
        _ => "All Time",
    };

    /// <summary>
    /// The span a period covers, start included, end not. The rolling ones count
    /// back from now: a week is 7 days, a month 30, three months 90. Year to Date
    /// starts at midnight on 1 January in <paramref name="zone"/>; Last Year is
    /// the previous calendar year there (the user's call, 2026-12-02). All Time
    /// has no start.
    /// </summary>
    public static (DateTimeOffset? From, DateTimeOffset To) Range(HistoryPeriod period, DateTimeOffset now, TimeZoneInfo zone)
    {
        var year = TimeZoneInfo.ConvertTime(now, zone).Year;
        return period switch
        {
            HistoryPeriod.LastWeek => (now.AddDays(-7), now),
            HistoryPeriod.LastMonth => (now.AddDays(-30), now),
            HistoryPeriod.LastThreeMonths => (now.AddDays(-90), now),
            HistoryPeriod.YearToDate => (NewYear(year, zone), now),
            HistoryPeriod.LastYear => (NewYear(year - 1, zone), NewYear(year, zone)),
            _ => (null, now),
        };
    }

    /// <summary>
    /// One calendar year in <paramref name="zone"/>, as the Year menu offers
    /// (the user's request, 2026-12-14, with the Spotify history going back to 2019).
    /// </summary>
    public static (DateTimeOffset From, DateTimeOffset To) YearRange(int year, TimeZoneInfo zone) =>
        (NewYear(year, zone), NewYear(year + 1, zone));

    /// <summary>The calendar years in <paramref name="zone"/> that hold a play, newest first: the Year menu's list.</summary>
    public static IReadOnlyList<int> Years(IEnumerable<Listen> listens, TimeZoneInfo zone) =>
        [.. listens
            .Where(l => l.IsPlay)
            .Select(l => TimeZoneInfo.ConvertTime(l.StartedAt, zone).Year)
            .Distinct()
            .OrderDescending()];

    private static DateTimeOffset NewYear(int year, TimeZoneInfo zone)
    {
        var midnight = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight));
    }
}

/// <summary>A period's totals. Minutes count every second heard; plays only listens that made one.</summary>
public sealed record HistoryTotals(long Plays, long HeardMs, int Artists, int Albums, int Songs)
{
    public long Minutes => HeardMs / 60_000;
}

/// <summary>One line of a top list. <see cref="Artist"/> is null on the artists list itself.</summary>
public sealed record HistoryEntry(string Name, string? Artist, long Plays, long HeardMs)
{
    public long Minutes => HeardMs / 60_000;
}

public enum HistoryOrder { Plays, Minutes }

public sealed record HistorySummary(
    HistoryTotals Totals,
    IReadOnlyList<HistoryEntry> Artists,
    IReadOnlyList<HistoryEntry> Albums,
    IReadOnlyList<HistoryEntry> Songs);

/// <summary>
/// Adds up listens for Listening History. Names are grouped loosely, as
/// <see cref="ListeningMatch.Key"/> compares them (case, accents and punctuation
/// don't count), so the phone's and the desktop's spellings of one artist are one
/// line; each line shows the spelling of its latest listen.
/// </summary>
public static class ListenStats
{
    public static HistorySummary Summarize(
        IEnumerable<Listen> listens, DateTimeOffset? from, DateTimeOffset to, int top, HistoryOrder order = HistoryOrder.Plays)
    {
        var fromMs = from?.ToUnixTimeMilliseconds() ?? long.MinValue;
        var toMs = to.ToUnixTimeMilliseconds();
        var inRange = listens.Where(l => l.At >= fromMs && l.At < toMs).ToList();

        var artists = new Tally();
        var albums = new Tally();
        var songs = new Tally();
        long plays = 0, heard = 0;

        foreach (var l in inRange.OrderBy(l => l.At))
        {
            var played = l.IsPlay;
            if (played)
                plays++;
            heard += l.HeardMs;

            var artistKey = ListeningMatch.Key(l.Artist);
            artists.Add(artistKey, Name(l.Artist, "Unknown Artist"), null, played, l.HeardMs);

            if (l.Album.Length > 0)
            {
                var albumArtist = l.AlbumArtist.Length > 0 ? l.AlbumArtist : l.Artist;
                albums.Add($"{ListeningMatch.Key(albumArtist)}\n{ListeningMatch.Key(l.Album)}",
                    l.Album, Name(albumArtist, "Unknown Artist"), played, l.HeardMs);
            }

            songs.Add($"{artistKey}\n{ListeningMatch.Key(l.Title)}",
                Name(l.Title, "Unknown Song"), Name(l.Artist, "Unknown Artist"), played, l.HeardMs);
        }

        return new HistorySummary(
            new HistoryTotals(plays, heard, artists.PlayedCount, albums.PlayedCount, songs.PlayedCount),
            artists.Top(top, order),
            albums.Top(top, order),
            songs.Top(top, order));
    }

    /// <summary>The latest plays, newest first. Listens that didn't make a play are left out.</summary>
    public static IReadOnlyList<Listen> Recent(IEnumerable<Listen> listens, int count) =>
        [.. listens.Where(l => l.IsPlay).OrderByDescending(l => l.At).Take(count)];

    private static string Name(string value, string fallback) => value.Length > 0 ? value : fallback;

    private sealed class Tally
    {
        private readonly Dictionary<string, (string Name, string? Artist, long Plays, long HeardMs)> _lines = new(StringComparer.Ordinal);

        /// <summary>Listens are added oldest first, so the name kept is the latest one's.</summary>
        public void Add(string key, string name, string? artist, bool played, long heardMs)
        {
            var have = _lines.GetValueOrDefault(key);
            _lines[key] = (name, artist, have.Plays + (played ? 1 : 0), have.HeardMs + heardMs);
        }

        public int PlayedCount => _lines.Values.Count(l => l.Plays > 0);

        /// <summary>
        /// The top lines by plays (minutes break a tie) or by minutes (plays break
        /// one). A line with no minutes, or ranked by plays with none, is left out.
        /// </summary>
        public IReadOnlyList<HistoryEntry> Top(int count, HistoryOrder order)
        {
            var lines = _lines.Values.Where(l => order == HistoryOrder.Plays ? l.Plays > 0 : l.HeardMs >= 60_000);
            var sorted = order == HistoryOrder.Plays
                ? lines.OrderByDescending(l => l.Plays).ThenByDescending(l => l.HeardMs)
                : lines.OrderByDescending(l => l.HeardMs).ThenByDescending(l => l.Plays);

            return [.. sorted
                .ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
                .Take(count)
                .Select(l => new HistoryEntry(l.Name, l.Artist, l.Plays, l.HeardMs))];
        }
    }
}

/// <summary>How Listening History words a time: "12 min ago", "Yesterday", "Oct 30".</summary>
public static class HistoryTime
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public static string Ago(DateTimeOffset at, DateTimeOffset now, TimeZoneInfo zone)
    {
        var gap = now - at;
        if (gap < TimeSpan.FromMinutes(1))
            return "Just now";
        if (gap < TimeSpan.FromHours(1))
            return $"{(int)gap.TotalMinutes} min ago";

        var day = TimeZoneInfo.ConvertTime(at, zone).Date;
        var today = TimeZoneInfo.ConvertTime(now, zone).Date;
        if (day == today)
            return (int)gap.TotalHours == 1 ? "1 hour ago" : $"{(int)gap.TotalHours} hours ago";
        if (day == today.AddDays(-1))
            return "Yesterday";

        return day.Year == today.Year
            ? day.ToString("MMM d", English)
            : day.ToString("MMM d, yyyy", English);
    }
}
