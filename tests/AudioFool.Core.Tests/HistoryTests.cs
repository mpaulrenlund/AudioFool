using System.Net;
using System.Text;
using System.Text.Json;
using AudioFool.Core.History;
using AudioFool.Core.Models;

namespace AudioFool.Core.Tests;

/// <summary>Listening History's own record (2026-12-02): the rules, the tracker, the log, the totals and the GitHub sync.</summary>
public class HistoryTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 2, 20, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "af-history-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static Track Song(string title, string artist = "Opeth", string album = "Damnation", string path = "", double seconds = 240) => new()
    {
        FilePath = path.Length > 0 ? path : $@"D:\Music\{artist}\{album}\{title}.flac",
        Title = title,
        Artist = artist,
        AlbumArtist = artist,
        Album = album,
        Duration = TimeSpan.FromSeconds(seconds),
    };

    private static Listen L(long at, long heardMs, string title = "Windowpane", string artist = "Opeth",
        string album = "Damnation", string device = "desktop", long lengthMs = 240_000) => new()
    {
        At = at,
        Device = device,
        Title = title,
        Artist = artist,
        Album = album,
        AlbumArtist = artist,
        LengthMs = lengthMs,
        HeardMs = heardMs,
    };

    private static long Ms(DateTimeOffset t) => t.ToUnixTimeMilliseconds();

    /// <summary>Plays a track from <paramref name="from"/> to <paramref name="to"/> seconds in 250 ms ticks.</summary>
    private static Listen? Play(ListenTracker tracker, double from, double to, ref DateTimeOffset now)
    {
        Listen? ended = null;
        for (var s = from; s <= to + 1e-9; s += 0.25)
        {
            now = now.AddMilliseconds(250);
            var result = tracker.Advance(TimeSpan.FromSeconds(s), now);
            ended ??= result;
        }
        return ended;
    }

    // ---- The rules ----

    [Theory]
    [InlineData(59_999, 240_000, false)]
    [InlineData(60_000, 240_000, true)]
    [InlineData(60_000, 0, true)] // length unknown: the minute rule
    [InlineData(28_000, 30_000, true)] // a short song heard to its last two seconds
    [InlineData(27_999, 30_000, false)]
    [InlineData(60_000, 61_000, true)]
    [InlineData(59_000, 61_000, true)] // just over a minute: the end still counts
    [InlineData(1_500, 3_000, true)] // never less than half
    [InlineData(1_499, 3_000, false)]
    public void A_play_is_a_minute_or_a_short_song_to_its_end(long heard, long length, bool play) =>
        Assert.Equal(play, ListenRules.IsPlay(heard, length));

    // ---- The tracker ----

    [Fact]
    public void A_listen_ends_when_the_next_song_starts_and_carries_the_time_heard()
    {
        var tracker = new ListenTracker("desktop");
        var now = T0;
        Assert.Null(tracker.Start(Song("Windowpane"), TimeSpan.FromMinutes(4), now));
        Play(tracker, 0, 70, ref now);

        var ended = tracker.Start(Song("In My Time of Need"), TimeSpan.FromMinutes(6), now);

        Assert.NotNull(ended);
        Assert.Equal("Windowpane", ended.Title);
        Assert.Equal(Ms(T0), ended.At);
        Assert.InRange(ended.HeardMs, 69_500, 70_500);
        Assert.True(ended.IsPlay);
        Assert.Equal("desktop", ended.Device);
    }

    [Fact]
    public void A_skipped_song_is_recorded_for_its_seconds_but_is_no_play()
    {
        var tracker = new ListenTracker("desktop");
        var now = T0;
        tracker.Start(Song("Windowpane"), TimeSpan.FromMinutes(4), now);
        Play(tracker, 0, 20, ref now);

        var ended = tracker.Stop();

        Assert.NotNull(ended);
        Assert.False(ended.IsPlay);
        Assert.InRange(ended.HeardMs, 19_500, 20_500);
    }

    [Fact]
    public void Under_a_second_is_not_recorded()
    {
        var tracker = new ListenTracker("desktop");
        var now = T0;
        tracker.Start(Song("Windowpane"), TimeSpan.FromMinutes(4), now);
        Play(tracker, 0, 0.5, ref now);

        Assert.Null(tracker.Stop());
    }

    [Fact]
    public void A_seek_forward_is_not_listening()
    {
        var tracker = new ListenTracker("desktop");
        var now = T0;
        tracker.Start(Song("Windowpane"), TimeSpan.FromMinutes(4), now);
        Play(tracker, 0, 10, ref now);
        Play(tracker, 200, 210, ref now);

        Assert.InRange(tracker.HeardMs, 19_000, 21_000);
    }

    [Fact]
    public void A_jump_back_to_the_start_ends_the_listen_and_begins_another()
    {
        var tracker = new ListenTracker("desktop");
        var now = T0;
        tracker.Start(Song("Windowpane"), TimeSpan.FromMinutes(4), now);
        Play(tracker, 0, 90, ref now);

        var ended = Play(tracker, 0, 5, ref now);

        Assert.NotNull(ended);
        Assert.True(ended.IsPlay);
        var next = tracker.Stop();
        Assert.NotNull(next);
        Assert.NotEqual(ended.At, next.At);
        Assert.InRange(next.HeardMs, 4_500, 5_500);
    }

    [Fact]
    public void The_same_file_starting_again_before_a_play_carries_on_the_listen()
    {
        // Switching output mode reopens the song through the track-change path.
        var tracker = new ListenTracker("desktop");
        var now = T0;
        tracker.Start(Song("Windowpane"), TimeSpan.FromMinutes(4), now);
        Play(tracker, 0, 40, ref now);

        Assert.Null(tracker.Start(Song("Windowpane"), TimeSpan.FromMinutes(4), now));
        Play(tracker, 0, 30, ref now);

        var ended = tracker.Stop();
        Assert.NotNull(ended);
        Assert.Equal(Ms(T0), ended.At);
        Assert.True(ended.IsPlay);
    }

    [Fact]
    public void A_retag_mid_song_is_what_the_listen_carries()
    {
        var tracker = new ListenTracker("desktop");
        var now = T0;
        tracker.Start(Song("Windowpain"), TimeSpan.FromMinutes(4), now);
        Play(tracker, 0, 10, ref now);

        Assert.True(tracker.Retag(Song("Windowpane", path: @"D:\Music\Opeth\Damnation\Windowpain.flac")));

        Assert.Equal("Windowpane", tracker.Stop()!.Title);
    }

    [Fact]
    public void A_song_without_tags_goes_by_its_file_name()
    {
        var listen = Listen.From(new Track { FilePath = @"D:\Music\x\03 Untitled.mp3" }, "desktop", T0, TimeSpan.Zero, 5_000);

        Assert.Equal("03 Untitled", listen.Title);
        Assert.Equal("", listen.Artist);
        Assert.Equal(0, listen.LengthMs);
    }

    // ---- The log ----

    [Fact]
    public void A_longer_copy_of_a_listen_replaces_a_shorter_one_and_never_the_reverse()
    {
        var log = ListenLog.Load(_dir, T0.UtcDateTime);
        log.Add(L(Ms(T0), 30_000));
        log.Add(L(Ms(T0), 90_000));
        log.Add(L(Ms(T0), 45_000));

        var only = Assert.Single(log.All());
        Assert.Equal(90_000, only.HeardMs);
    }

    [Fact]
    public void Listens_are_filed_by_device_and_UTC_month()
    {
        Assert.Equal("desktop-2026-12.json", ListenLog.FileNameFor(L(Ms(T0), 1_000)));
        Assert.Equal("phone-2026-11.json", ListenLog.FileNameFor(L(Ms(new DateTimeOffset(2026, 11, 30, 23, 59, 0, TimeSpan.Zero)), 1_000, device: "phone")));
        Assert.True(ListenLog.IsFileName("phone-2026-11.json"));
        Assert.False(ListenLog.IsFileName("README.md"));
        Assert.False(ListenLog.IsFileName("../desktop-2026-11.json"));
    }

    [Fact]
    public void The_log_reads_back_what_it_saved()
    {
        var log = ListenLog.Load(_dir, T0.UtcDateTime);
        log.Add(L(Ms(T0), 70_000));
        log.Add(L(Ms(T0.AddMonths(-1)), 80_000, title: "Death Whispered a Lullaby"));
        log.Save();

        Assert.False(log.HasUnsaved);
        Assert.True(File.Exists(Path.Combine(_dir, "desktop-2026-12.json")));
        Assert.True(File.Exists(Path.Combine(_dir, "desktop-2026-11.json")));

        var again = ListenLog.Load(_dir, T0.UtcDateTime);
        Assert.Equal(2, again.All().Count);
        Assert.False(again.HasUnsaved);
        Assert.Contains(again.All(), l => l.Title == "Death Whispered a Lullaby" && l.HeardMs == 80_000);
    }

    [Fact]
    public void The_file_format_is_the_one_both_apps_share()
    {
        var json = Encoding.UTF8.GetString(ListenLog.Serialize([L(1764705600000, 70_000)]));
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(1, root.GetProperty("version").GetInt32());
        var listen = root.GetProperty("listens")[0];
        Assert.Equal(1764705600000, listen.GetProperty("at").GetInt64());
        Assert.Equal("desktop", listen.GetProperty("device").GetString());
        Assert.Equal("Windowpane", listen.GetProperty("title").GetString());
        Assert.Equal("Opeth", listen.GetProperty("artist").GetString());
        Assert.Equal("Damnation", listen.GetProperty("album").GetString());
        Assert.Equal("Opeth", listen.GetProperty("albumArtist").GetString());
        Assert.Equal(240_000, listen.GetProperty("lengthMs").GetInt64());
        Assert.Equal(70_000, listen.GetProperty("heardMs").GetInt64());
        Assert.Equal(8, listen.EnumerateObject().Count());
    }

    [Fact]
    public void The_same_listens_give_the_same_bytes_whatever_the_order()
    {
        var a = ListenLog.Serialize([L(3, 1_000), L(1, 1_000), L(2, 1_000)]);
        var b = ListenLog.Serialize([L(2, 1_000), L(3, 1_000), L(1, 1_000)]);

        Assert.Equal(a, b);
    }

    [Fact]
    public void A_merge_says_what_each_side_lacked()
    {
        var log = ListenLog.Load(_dir, T0.UtcDateTime);
        log.Add(L(1_000, 70_000));
        log.Add(L(2_000, 70_000));
        const string name = "desktop-1970-01.json";

        var (gained, otherLacks) = log.Merge(name, [L(1_000, 70_000), L(3_000, 70_000)]);
        Assert.True(gained);
        Assert.True(otherLacks);
        Assert.Equal(3, log.All().Count);

        (gained, otherLacks) = log.Merge(name, [L(1_000, 70_000), L(2_000, 70_000), L(3_000, 70_000)]);
        Assert.False(gained);
        Assert.False(otherLacks);

        // The other copy heard less of a listen: it lacks the longer one.
        (gained, otherLacks) = log.Merge(name, [L(1_000, 10_000), L(2_000, 70_000), L(3_000, 70_000)]);
        Assert.False(gained);
        Assert.True(otherLacks);
    }

    [Fact]
    public void A_damaged_file_is_skipped_not_fatal()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "phone-2026-12.json"), "{ not json");
        File.WriteAllText(Path.Combine(_dir, "notes.json"), "{}");

        var log = ListenLog.Load(_dir, T0.UtcDateTime);

        Assert.Empty(log.All());
    }

    // ---- The periods and totals ----

    [Fact]
    public void Year_to_date_and_last_year_are_calendar_years_in_the_local_zone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5");
        var now = new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero); // still 31 Dec 2025 there

        var (ytdFrom, ytdTo) = HistoryPeriods.Range(HistoryPeriod.YearToDate, now, zone);
        Assert.Equal(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.FromHours(-5)), ytdFrom);
        Assert.Equal(now, ytdTo);

        var (lastFrom, lastTo) = HistoryPeriods.Range(HistoryPeriod.LastYear, now, zone);
        Assert.Equal(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.FromHours(-5)), lastFrom);
        Assert.Equal(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.FromHours(-5)), lastTo);
    }

    [Fact]
    public void The_rolling_periods_count_back_from_now()
    {
        Assert.Equal(T0.AddDays(-7), HistoryPeriods.Range(HistoryPeriod.LastWeek, T0, TimeZoneInfo.Utc).From);
        Assert.Equal(T0.AddDays(-30), HistoryPeriods.Range(HistoryPeriod.LastMonth, T0, TimeZoneInfo.Utc).From);
        Assert.Equal(T0.AddDays(-90), HistoryPeriods.Range(HistoryPeriod.LastThreeMonths, T0, TimeZoneInfo.Utc).From);
        Assert.Null(HistoryPeriods.Range(HistoryPeriod.AllTime, T0, TimeZoneInfo.Utc).From);
    }

    [Fact]
    public void Totals_count_plays_and_every_second_heard()
    {
        Listen[] listens =
        [
            L(Ms(T0.AddHours(-1)), 120_000),
            L(Ms(T0.AddHours(-2)), 30_000), // a skip: minutes, no play
            L(Ms(T0.AddHours(-3)), 90_000, title: "Ending Credits", device: "phone"),
            L(Ms(T0.AddDays(-10)), 600_000), // outside the week
        ];

        var week = ListenStats.Summarize(listens, T0.AddDays(-7), T0, top: 10);

        Assert.Equal(2, week.Totals.Plays);
        Assert.Equal(240_000, week.Totals.HeardMs);
        Assert.Equal(4, week.Totals.Minutes);
        Assert.Equal(1, week.Totals.Artists);
        Assert.Equal(1, week.Totals.Albums);
        Assert.Equal(2, week.Totals.Songs);

        var all = ListenStats.Summarize(listens, null, T0, top: 10);
        Assert.Equal(3, all.Totals.Plays);
        Assert.Equal(14, all.Totals.Minutes);
    }

    [Fact]
    public void Spellings_that_differ_only_loosely_are_one_line_named_as_last_heard()
    {
        Listen[] listens =
        [
            L(1_000, 70_000, artist: "Beyonce & Jay-Z", title: "Drunk in Love"),
            L(2_000, 70_000, artist: "Beyoncé and JAY-Z", title: "Drunk In Love", device: "phone"),
        ];

        var summary = ListenStats.Summarize(listens, null, T0, top: 10);

        var artist = Assert.Single(summary.Artists);
        Assert.Equal("Beyoncé and JAY-Z", artist.Name);
        Assert.Equal(2, artist.Plays);
        var song = Assert.Single(summary.Songs);
        Assert.Equal("Drunk In Love", song.Name);
        Assert.Equal("Beyoncé and JAY-Z", song.Artist);
    }

    [Fact]
    public void Top_lists_rank_by_plays_or_by_minutes()
    {
        Listen[] listens =
        [
            L(1_000, 61_000, artist: "Short Songs"),
            L(2_000, 61_000, artist: "Short Songs"),
            L(3_000, 61_000, artist: "Short Songs"),
            L(4_000, 1_200_000, artist: "Long Songs", lengthMs: 1_300_000),
        ];

        var byPlays = ListenStats.Summarize(listens, null, T0, top: 10, HistoryOrder.Plays);
        Assert.Equal(["Short Songs", "Long Songs"], byPlays.Artists.Select(a => a.Name));

        var byMinutes = ListenStats.Summarize(listens, null, T0, top: 10, HistoryOrder.Minutes);
        Assert.Equal(["Long Songs", "Short Songs"], byMinutes.Artists.Select(a => a.Name));
        Assert.Equal(20, byMinutes.Artists[0].Minutes);
    }

    [Fact]
    public void Recent_lists_plays_newest_first()
    {
        Listen[] listens = [L(1_000, 70_000, title: "A"), L(2_000, 5_000, title: "B"), L(3_000, 70_000, title: "C")];

        Assert.Equal(["C", "A"], ListenStats.Recent(listens, 10).Select(l => l.Title));
    }

    // ---- The Last.fm import ----

    [Fact]
    public void A_last_fm_export_is_read_by_its_header()
    {
        const string csv = "﻿uts,utc_time,artist,artist_mbid,album,album_mbid,track,track_mbid\r\n"
            + "\"1796243056\",\"02 Dec 2026, 20:24\",\"Northlane\",\"\",\"Anemoia\",\"x\",\"S∈GA (feat. MANON)\",\"\"\r\n"
            + "\"1796242791\",\"02 Dec 2026, 20:19\",\"Crosby, Stills & Nash\",\"\",\"CSN\",\"\",\"Say \"\"Hello\"\"\",\"\"\r\n"
            + "\"not a time\",\"\",\"Someone\",\"\",\"\",\"\",\"Song\",\"\"\r\n"
            + "\"1796242500\",\"\",\"\",\"\",\"\",\"\",\"No Artist\",\"\"\r\n";

        var rows = LastFmImport.ParseCsv(csv);

        Assert.Equal(2, rows.Count);
        Assert.Equal(new ScrobbleRow(1796243056, "Northlane", "Anemoia", "S∈GA (feat. MANON)"), rows[0]);
        Assert.Equal(new ScrobbleRow(1796242791, "Crosby, Stills & Nash", "CSN", "Say \"Hello\""), rows[1]);
    }

    [Fact]
    public void Columns_may_come_in_any_order_but_must_be_there()
    {
        var rows = LastFmImport.ParseCsv("track,album,artist,uts\nWindowpane,Damnation,Opeth,1700000000\n");
        Assert.Equal(new ScrobbleRow(1700000000, "Opeth", "Damnation", "Windowpane"), Assert.Single(rows));

        Assert.Throws<FormatException>(() => LastFmImport.ParseCsv("artist,track\nOpeth,Windowpane\n"));
    }

    [Fact]
    public void A_scrobble_is_a_play_of_the_song_s_length_or_the_library_s_average()
    {
        Track[] library =
        [
            Song("Windowpane (2003 Remaster)", seconds: 463),
            Song("Death Whispered a Lullaby", seconds: 357),
            Song("Hope Leaves", seconds: 270),
        ];

        var listens = LastFmImport.ToListens(
            [new ScrobbleRow(1_700_000_000, "OPETH", "Damnation", "Windowpane"), new ScrobbleRow(1_700_001_000, "Stranger", "", "Unknown Song")],
            library, own: []);

        Assert.Equal(2, listens.Count);
        var known = listens[0];
        Assert.Equal(LastFmImport.Device, known.Device);
        Assert.Equal(1_700_000_000_000, known.At);
        Assert.Equal(463_000, known.LengthMs);
        Assert.Equal(463_000, known.HeardMs);
        Assert.True(known.IsPlay);
        Assert.Equal(363_333, listens[1].HeardMs); // (463 + 357 + 270) / 3 seconds
        Assert.True(listens[1].IsPlay);
        Assert.Equal("lastfm-2023-11.json", ListenLog.FileNameFor(known));
    }

    [Fact]
    public void Scrobbles_sharing_a_second_are_each_kept_in_the_same_order_every_time()
    {
        ScrobbleRow a = new(1_777_264_831, "Northlane", "Live At The Roundhouse", "Jinn (Live)");
        ScrobbleRow b = new(1_777_264_831, "Northlane", "Live At The Roundhouse", "DETAILS MATTER (LIVE)");

        var one = LastFmImport.ToListens([a, b], [], own: []);
        var two = LastFmImport.ToListens([b, a], [], own: []);

        Assert.Equal(2, one.Select(l => l.Key).Distinct().Count());
        Assert.Equal(one.OrderBy(l => l.At).Select(l => (l.At, l.Title)), two.OrderBy(l => l.At).Select(l => (l.At, l.Title)));
        Assert.Equal([1_777_264_831_000, 1_777_264_831_001], one.Select(l => l.At).Order());

        var log = ListenLog.Load(_dir, T0.UtcDateTime);
        foreach (var l in one)
            log.Add(l);
        Assert.Equal(2, log.All().Count);
    }

    [Fact]
    public void A_scrobble_audiofool_recorded_itself_is_left_out()
    {
        var at = Ms(T0);
        Listen[] own =
        [
            L(at + 60_000, 249_000, title: "NEED2FEEL", artist: "Northlane"), // a minute after: the same listen
            L(at + 2_000_000, 249_000, title: "Crucified", artist: "Northlane"),
            L(at, 249_000, title: "Deathwish", artist: "Northlane", device: LastFmImport.Device), // an earlier import doesn't count
        ];

        var listens = LastFmImport.ToListens(
        [
            new ScrobbleRow(at / 1000, "Northlane", "Anemoia", "Need2Feel"),
            new ScrobbleRow(at / 1000, "Northlane", "Anemoia", "Crucified"), // 33 minutes from its own listen
            new ScrobbleRow(at / 1000, "Northlane", "Anemoia", "Deathwish"),
        ], [], own);

        Assert.Equal(["Crucified", "Deathwish"], listens.Select(l => l.Title).Order());
    }

    // ---- The Spotify import ----

    [Fact]
    public void A_spotify_export_gives_its_songs_and_leaves_out_podcasts()
    {
        const string json = """
            [
              {"ts": "2023-05-06T15:12:00Z", "platform": "android", "ms_played": 200000, "ip_addr": "10.0.0.1",
               "master_metadata_track_name": "Windowpane", "master_metadata_album_artist_name": "Opeth",
               "master_metadata_album_album_name": "Damnation", "episode_name": null},
              {"ts": "2023-05-06T16:00:00Z", "ms_played": 900000, "master_metadata_track_name": null,
               "master_metadata_album_artist_name": null, "episode_name": "A podcast", "episode_show_name": "Show"},
              {"ts": "2023-05-06T17:00:00Z", "ms_played": 5000, "master_metadata_track_name": "Hope Leaves",
               "master_metadata_album_artist_name": "Opeth", "master_metadata_album_album_name": null}
            ]
            """;

        var streams = SpotifyImport.ParseJson(json);

        Assert.Equal(2, streams.Count);
        Assert.Equal(new SpotifyStream(new DateTimeOffset(2023, 5, 6, 15, 12, 0, TimeSpan.Zero), 200_000, "Opeth", "Damnation", "Windowpane"), streams[0]);
        Assert.Equal("", streams[1].Album);
        Assert.Throws<FormatException>(() => SpotifyImport.ParseJson("""{"ts": "2023-05-06T15:12:00Z"}"""));
    }

    [Fact]
    public void A_stream_starts_its_time_played_before_it_ended_and_keeps_that_time_as_heard()
    {
        var ended = new DateTimeOffset(2023, 5, 6, 15, 12, 0, TimeSpan.Zero);
        var listens = SpotifyImport.ToListens(
        [
            new SpotifyStream(ended, 200_000, "Opeth", "Damnation", "Windowpane"),
            new SpotifyStream(ended.AddHours(1), 30_000, "Northlane", "Anemoia", "Clarity"),
            new SpotifyStream(ended.AddHours(2), 400, "Northlane", "Anemoia", "Eclipse"), // under a second
        ], [Song("Windowpane", seconds: 463)], own: []);

        Assert.Equal(2, listens.Count);
        var known = listens[0];
        Assert.Equal(SpotifyImport.Device, known.Device);
        Assert.Equal(Ms(ended) - 200_000, known.At);
        Assert.Equal(200_000, known.HeardMs);
        Assert.Equal(463_000, known.LengthMs);   // the library's length
        Assert.Equal("", known.AlbumArtist);
        Assert.True(known.IsPlay);

        Assert.Equal(0, listens[1].LengthMs);    // not in the library
        Assert.False(listens[1].IsPlay);         // a skip: minutes only
    }

    [Fact]
    public void Streams_starting_on_one_millisecond_are_each_kept_in_the_same_order_every_time()
    {
        var ended = new DateTimeOffset(2023, 5, 6, 15, 12, 0, TimeSpan.Zero);
        var a = new SpotifyStream(ended, 3_000, "Opeth", "Damnation", "Windowpane");
        var b = new SpotifyStream(ended, 3_000, "Opeth", "Damnation", "Hope Leaves");

        var one = SpotifyImport.ToListens([a, b], [], own: []);
        var two = SpotifyImport.ToListens([b, a], [], own: []);

        Assert.Equal(one, two);
        Assert.Equal([Ms(ended) - 3_000, Ms(ended) - 2_999], one.Select(l => l.At));
    }

    [Fact]
    public void A_stream_another_device_holds_is_left_out_but_an_earlier_spotify_import_is_not()
    {
        var start = Ms(T0);
        Listen[] own =
        [
            L(start + 120_000, 249_000, title: "NEED2FEEL", artist: "Northlane", device: LastFmImport.Device), // two minutes off: the same play
            L(start + 2_000_000, 249_000, title: "Crucified", artist: "Northlane", device: LastFmImport.Device),
            L(start, 249_000, title: "Deathwish", artist: "Northlane", device: SpotifyImport.Device),
        ];

        var listens = SpotifyImport.ToListens(
        [
            new SpotifyStream(T0.AddMilliseconds(249_000), 249_000, "Northlane", "Anemoia", "Need2Feel"),
            new SpotifyStream(T0.AddMilliseconds(249_000), 249_000, "Northlane", "Anemoia", "Crucified"),
            new SpotifyStream(T0.AddMilliseconds(249_000), 249_000, "Northlane", "Anemoia", "Deathwish"),
        ], [], own);

        Assert.Equal(["Crucified", "Deathwish"], listens.Select(l => l.Title).Order());
    }

    [Fact]
    public void A_year_is_a_calendar_year_in_the_local_zone_and_the_menu_lists_years_with_a_play()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5");

        var (from, to) = HistoryPeriods.YearRange(2023, zone);
        Assert.Equal(new DateTimeOffset(2023, 1, 1, 0, 0, 0, TimeSpan.FromHours(-5)), from);
        Assert.Equal(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.FromHours(-5)), to);

        var years = HistoryPeriods.Years(
        [
            L(Ms(new DateTimeOffset(2024, 1, 1, 3, 0, 0, TimeSpan.Zero)), 200_000),   // still 2023 there
            L(Ms(new DateTimeOffset(2019, 6, 1, 0, 0, 0, TimeSpan.Zero)), 200_000),
            L(Ms(new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero)), 200_000),
            L(Ms(new DateTimeOffset(2021, 6, 1, 0, 0, 0, TimeSpan.Zero)), 5_000),     // a skip only: no play that year
        ], zone);

        Assert.Equal([2025, 2023, 2019], years);
    }

    // ---- The recorder ----

    [Fact]
    public void The_recorder_saves_a_listen_in_progress_and_the_finished_one()
    {
        var clock = new ManualClock(T0);
        var log = ListenLog.Load(_dir, T0.UtcDateTime);
        var recorder = new ListenRecorder(log, "desktop", clock);
        var plays = new List<Listen>();
        recorder.PlayRecorded += (_, l) => plays.Add(l);

        var song = Song("Windowpane");
        recorder.TrackStarted(song, song.Duration);
        for (var s = 0.25; s <= 31; s += 0.25)
        {
            clock.Advance(TimeSpan.FromMilliseconds(250));
            recorder.Advance(TimeSpan.FromSeconds(s), song);
        }

        var sofar = Assert.Single(log.All());
        Assert.InRange(sofar.HeardMs, 30_000, 31_000);
        Assert.Empty(plays);

        for (var s = 31.25; s <= 75; s += 0.25)
        {
            clock.Advance(TimeSpan.FromMilliseconds(250));
            recorder.Advance(TimeSpan.FromSeconds(s), song);
        }
        recorder.Stopped();
        recorder.Flush(TimeSpan.FromSeconds(5));

        var done = Assert.Single(ListenLog.Load(_dir, T0.UtcDateTime).All());
        Assert.InRange(done.HeardMs, 74_500, 75_500);
        Assert.Single(plays);
    }

    [Fact]
    public void The_recorder_skips_ticks_of_the_next_song_before_its_track_change()
    {
        var clock = new ManualClock(T0);
        var log = ListenLog.Load(_dir, T0.UtcDateTime);
        var recorder = new ListenRecorder(log, "desktop", clock);
        var first = Song("Windowpane");
        recorder.TrackStarted(first, first.Duration);
        for (var s = 0.25; s <= 70; s += 0.25)
            recorder.Advance(TimeSpan.FromSeconds(s), first);

        // Gapless: the audio is already on the next song, the change not yet posted.
        recorder.Advance(TimeSpan.FromSeconds(0.25), Song("In My Time of Need"));
        recorder.Advance(TimeSpan.FromSeconds(0.5), Song("In My Time of Need"));
        recorder.Stopped();

        var only = Assert.Single(log.All());
        Assert.True(only.IsPlay);
    }

    // ---- The sync ----

    [Fact]
    public async Task Two_devices_see_each_others_listens_through_the_repository()
    {
        var github = new FakeGitHub();
        var (desktop, desktopSync) = Device("desktop", github);
        var (phone, phoneSync) = Device("phone", github);

        desktop.Add(L(Ms(T0), 70_000));
        phone.Add(L(Ms(T0.AddMinutes(5)), 80_000, device: "phone", title: "Ending Credits"));

        await desktopSync.SyncAsync(T0, default);
        await phoneSync.SyncAsync(T0, default);
        await desktopSync.SyncAsync(T0, default);

        Assert.Equal(2, desktop.All().Count);
        Assert.Equal(2, phone.All().Count);
        Assert.Equal(["desktop-2026-12.json", "phone-2026-12.json"], github.Files.Keys.Order());
    }

    [Fact]
    public async Task A_sync_with_nothing_new_is_one_request()
    {
        var github = new FakeGitHub();
        var (desktop, sync) = Device("desktop", github);
        desktop.Add(L(Ms(T0), 70_000));
        await sync.SyncAsync(T0, default);
        github.Requests.Clear();

        var result = await sync.SyncAsync(T0, default);

        Assert.Equal(["GET listens"], github.Requests);
        Assert.Equal(0, result.Downloaded);
        Assert.Equal(0, result.Uploaded);
    }

    [Fact]
    public async Task A_listen_added_since_the_last_sync_is_uploaded()
    {
        var github = new FakeGitHub();
        var (desktop, sync) = Device("desktop", github);
        desktop.Add(L(Ms(T0), 70_000));
        await sync.SyncAsync(T0, default);

        desktop.Add(L(Ms(T0.AddMinutes(10)), 70_000));
        var result = await sync.SyncAsync(T0, default);

        Assert.Equal(1, result.Uploaded);
        Assert.Equal(2, ListenLog.Parse(github.Files["desktop-2026-12.json"]).Count);
    }

    [Fact]
    public async Task A_device_that_lost_its_files_gets_them_back_and_adds_to_them()
    {
        var github = new FakeGitHub();
        var (old, oldSync) = Device("phone", github);
        old.Add(L(Ms(T0), 70_000, device: "phone"));
        await oldSync.SyncAsync(T0, default);

        // Reinstalled: an empty folder, and a new listen before the first sync.
        var (fresh, freshSync) = Device("phone", github, "fresh");
        fresh.Add(L(Ms(T0.AddHours(1)), 70_000, device: "phone"));
        await freshSync.SyncAsync(T0, default);

        Assert.Equal(2, fresh.All().Count);
        Assert.Equal(2, ListenLog.Parse(github.Files["phone-2026-12.json"]).Count);
    }

    [Fact]
    public async Task A_file_written_meanwhile_by_the_other_side_is_merged_on_the_next_sync()
    {
        var github = new FakeGitHub();
        var (a, aSync) = Device("desktop", github, "a");
        a.Add(L(Ms(T0), 70_000));
        await aSync.SyncAsync(T0, default);

        var (b, bSync) = Device("desktop", github, "b");
        b.Add(L(Ms(T0.AddMinutes(1)), 70_000));
        github.ConflictOnce = true;

        var ex = await Assert.ThrowsAsync<GitHubException>(() => bSync.SyncAsync(T0, default));
        Assert.True(ex.IsConflict);

        // Theirs, ours, and the one the other write added.
        await bSync.SyncAsync(T0, default);
        Assert.Equal(3, ListenLog.Parse(github.Files["desktop-2026-12.json"]).Count);
        Assert.Equal(3, b.All().Count);
    }

    [Fact]
    public async Task A_rejected_token_is_said_plainly()
    {
        var github = new FakeGitHub { Status = HttpStatusCode.Unauthorized };
        var (_, sync) = Device("desktop", github);

        var ex = await Assert.ThrowsAsync<GitHubException>(() => sync.SyncAsync(T0, default));

        Assert.True(ex.IsAuthFailure);
        Assert.Contains("token", ex.Message);
    }

    [Fact]
    public void The_blob_sha_is_gits()
    {
        // git hash-object of a file holding "hello\n".
        Assert.Equal("ce013625030ba8dba906f756967f9e9ca394464a", GitHubContents.BlobSha("hello\n"u8.ToArray()));
    }

    [Theory]
    [InlineData("mpaulrenlund/audiofool-listens", true)]
    [InlineData(" owner/name ", true)]
    [InlineData("owner", false)]
    [InlineData("https://github.com/owner/name", false)]
    [InlineData("owner/name/extra", false)]
    public void A_repository_is_owner_slash_name(string repo, bool ok) => Assert.Equal(ok, GitHubContents.IsRepoName(repo));

    [Theory]
    [InlineData("me/listens", "me/listens")]
    [InlineData("https://github.com/me/listens", "me/listens")]
    [InlineData("https://github.com/me/listens.git", "me/listens")]
    [InlineData(" github.com/me/listens/ ", "me/listens")]
    [InlineData("https://gitlab.com/me/listens", null)]
    [InlineData("listens", null)]
    [InlineData("", null)]
    public void A_pasted_address_gives_the_repository(string input, string? repo) =>
        Assert.Equal(repo, GitHubContents.RepoFromInput(input));

    private (ListenLog Log, ListenSync Sync) Device(string device, FakeGitHub github, string? folder = null)
    {
        var dir = Path.Combine(_dir, folder ?? device);
        var log = ListenLog.Load(Path.Combine(dir, "listens"), T0.UtcDateTime);
        var remote = new GitHubContents("me/listens", "token", new HttpClient(github));
        return (log, new ListenSync(log, remote, Path.Combine(dir, "sync.json")));
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public void Advance(TimeSpan by) => _now += by;
        public override DateTimeOffset GetUtcNow() => _now;
    }

    /// <summary>GitHub's contents API for one folder, in memory, refusing a write over a stale sha as GitHub does.</summary>
    private sealed class FakeGitHub : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = new(StringComparer.Ordinal);
        public List<string> Requests { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public bool ConflictOnce { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            if (Status != HttpStatusCode.OK)
                return new HttpResponseMessage(Status) { Content = new StringContent("{}") };

            var path = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath);
            const string prefix = "/repos/me/listens/contents/";
            Assert.StartsWith(prefix, path);
            path = path[prefix.Length..];
            Requests.Add($"{request.Method} {path}");

            if (request.Method == HttpMethod.Get && path == "listens")
            {
                if (Files.Count == 0)
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                var list = Files.Select(f => new { name = f.Key, sha = GitHubContents.BlobSha(f.Value), type = "file" });
                return Json(list);
            }

            var name = path["listens/".Length..];
            if (request.Method == HttpMethod.Get)
            {
                Assert.Contains("raw", request.Headers.Accept.ToString());
                return Files.TryGetValue(name, out var bytes)
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                    : new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var sha = body.RootElement.TryGetProperty("sha", out var s) ? s.GetString() : null;
            var current = Files.TryGetValue(name, out var have) ? GitHubContents.BlobSha(have) : null;
            if (ConflictOnce || sha != current)
            {
                if (ConflictOnce && current is not null)
                {
                    // Someone else's write lands first.
                    var theirs = ListenLog.Parse(have!).Append(L(Ms(T0.AddMinutes(30)), 70_000, title: "Theirs"));
                    Files[name] = ListenLog.Serialize(theirs);
                }
                ConflictOnce = false;
                return new HttpResponseMessage(HttpStatusCode.Conflict);
            }

            var content = Convert.FromBase64String(body.RootElement.GetProperty("content").GetString()!);
            Files[name] = content;
            return Json(new { content = new { sha = GitHubContents.BlobSha(content) } });
        }

        private static HttpResponseMessage Json(object value) =>
            new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
    }
}
