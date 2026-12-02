using System.Net;
using System.Text;
using System.Text.Json;
using AudioFool.Core.Lyrics;

namespace AudioFool.Core.Tests;

/// <summary>
/// The Lyrics window's Core, ported with the phone's tests: reading LRC, the
/// song's own .lrc file and tags, and LRCLIB. The lyrics below are made up;
/// LRCLIB's answers are made up in its shape.
/// </summary>
public class LyricsTests
{
    private static SongLyrics? Parse(string text) => Lrc.Parse(text, LyricsSource.LrcFile);

    private static LyricLine L(long ms, string text) => new(ms, text);

    // ---------------------------------------------------------------- LRC

    [Fact]
    public void Timed_lines_are_read_with_their_times_in_milliseconds()
    {
        var lyrics = Parse("[00:01.00]First line\n[00:04.5]Second line\n[01:02.345]Third line\n[2:03]Fourth")!;
        Assert.True(lyrics.Synced);
        Assert.Equal([L(1000, "First line"), L(4500, "Second line"), L(62345, "Third line"), L(123000, "Fourth")], lyrics.Lines);
    }

    [Fact]
    public void A_fraction_after_a_colon_is_read_as_one_after_a_point() =>
        Assert.Equal(L(61250, "Line"), Assert.Single(Parse("[01:01:25]Line")!.Lines));

    [Fact]
    public void A_line_with_several_times_is_sung_at_each_in_time_order()
    {
        var lyrics = Parse("[00:10.00][01:30.00]Chorus\n[00:20.00]Verse")!;
        Assert.Equal([L(10000, "Chorus"), L(20000, "Verse"), L(90000, "Chorus")], lyrics.Lines);
    }

    [Fact]
    public void Information_lines_are_left_out_and_brackets_that_are_lyrics_are_kept()
    {
        const string text = "[ar:Some Artist]\n[ti:Some Title]\n[al:Some Album]\n[by:someone]\n[length: 03:21]\n[#:a comment]\n[00:01.00][Chorus]\n[00:02.00]Words";
        Assert.Equal([L(1000, "[Chorus]"), L(2000, "Words")], Parse(text)!.Lines);
    }

    [Fact]
    public void The_offset_moves_every_line_plus_being_sooner()
    {
        Assert.Equal([4500L, 9500L], Parse("[offset:+500]\n[00:05.00]A\n[00:10.00]B")!.Lines.Select(l => l.StartMs));
        Assert.Equal([5250L], Parse("[offset:-250]\n[00:05.00]A")!.Lines.Select(l => l.StartMs));
        Assert.Equal([0L], Parse("[offset:2000]\n[00:01.00]A")!.Lines.Select(l => l.StartMs));
    }

    [Fact]
    public void Word_times_inside_a_line_are_left_out() =>
        Assert.Equal("Hello there world", Assert.Single(Parse("[00:01.00]<00:01.00>Hello <00:01.50>there <00:02.00>world")!.Lines).Text);

    [Fact]
    public void Timed_pauses_stay_but_never_two_together_at_the_start_or_untimed_lines_in_timed_lyrics()
    {
        const string text = "[00:00.00]\n[00:01.00]One\n[00:02.00]\n[00:03.00]\nCredit line\n[00:04.00]Two\n[00:09.00]";
        Assert.Equal([L(1000, "One"), L(2000, ""), L(4000, "Two"), L(9000, "")], Parse(text)!.Lines);
    }

    [Fact]
    public void Text_with_no_times_is_plain_lyrics_verses_kept_apart_once()
    {
        var lyrics = Parse("\uFEFF\r\nFirst line\r\nSecond line\r\n\r\n\r\nNext verse\r\n\r\n")!;
        Assert.False(lyrics.Synced);
        Assert.Equal(["First line", "Second line", "", "Next verse"], lyrics.Lines.Select(l => l.Text));
        Assert.All(lyrics.Lines, l => Assert.Equal(-1, l.StartMs));
    }

    [Fact]
    public void No_words_is_no_lyrics()
    {
        Assert.Null(Parse(""));
        Assert.Null(Parse("[ar:Artist]\n[ti:Title]\n\n"));
        Assert.Null(Parse("[00:01.00]\n[00:02.00]"));
    }

    [Fact]
    public void The_line_being_sung_is_the_last_one_started()
    {
        var lyrics = Parse("[00:01.00]A\n[00:05.00]B\n[00:09.00]C")!;
        Assert.Equal(-1, lyrics.LineAt(0));
        Assert.Equal(-1, lyrics.LineAt(999));
        Assert.Equal(0, lyrics.LineAt(1000));
        Assert.Equal(0, lyrics.LineAt(4999));
        Assert.Equal(1, lyrics.LineAt(5000));
        Assert.Equal(2, lyrics.LineAt(600_000));
        Assert.Equal(-1, Parse("A\nB")!.LineAt(5000));
    }

    [Fact]
    public void Timed_lyrics_are_picked_over_plain_ones_then_the_first()
    {
        const string plain = "Just words";
        const string timed = "[00:01.00]Timed words";
        Assert.Equal(LyricsSource.Tags, Lrc.Pick([(plain, LyricsSource.LrcFile), (timed, LyricsSource.Tags)])!.Source);
        Assert.Equal(LyricsSource.LrcFile, Lrc.Pick([(plain, LyricsSource.LrcFile), ("Other", LyricsSource.Tags)])!.Source);
        Assert.Equal(LyricsSource.Tags, Lrc.Pick([("", LyricsSource.LrcFile), (plain, LyricsSource.Tags)])!.Source);
        Assert.Null(Lrc.Pick([]));
    }

    [Fact]
    public void A_SYLT_frame_is_written_out_as_LRC_lines()
    {
        var lrc = LocalLyrics.SyltAsLrc([(1000, "One"), (62_345, " Two\nlines "), (3_600_000, null)]);
        Assert.Equal("[00:01.000]One\n[01:02.345]Two lines\n[60:00.000]\n", lrc);
        Assert.Equal([L(1000, "One"), L(62345, "Two lines"), L(3_600_000, "")], Lrc.Parse(lrc, LyricsSource.Tags)!.Lines);
    }

    // ------------------------------------------------------------- .lrc file

    [Fact]
    public void The_lrc_file_sits_beside_the_song_with_the_same_name()
    {
        Assert.Equal(@"D:\Music\A\03 Song.lrc", LrcFile.PathFor(@"D:\Music\A\03 Song.flac"));
        Assert.Equal(@"D:\Music\v1.0\Song.lrc", LrcFile.PathFor(@"D:\Music\v1.0\Song"));
    }

    [Fact]
    public void The_lrc_file_is_read_beside_the_song_and_none_is_null()
    {
        var dir = Directory.CreateTempSubdirectory("lyrics").FullName;
        try
        {
            var song = Path.Combine(dir, "01 Song.flac");
            File.WriteAllBytes(song, new byte[4]);
            Assert.Null(LrcFile.Read(song));
            Assert.Null(LocalLyrics.Read(song));

            File.WriteAllText(Path.Combine(dir, "01 Song.LRC"), "[00:01.00]Ça va", new UTF8Encoding(false));
            Assert.Equal("[00:01.00]Ça va", LrcFile.Read(song));
            var lyrics = LocalLyrics.Read(song)!;
            Assert.True(lyrics.Synced);
            Assert.Equal(LyricsSource.LrcFile, lyrics.Source);

            Assert.Null(LrcFile.Read(Path.Combine(dir, "missing folder", "02 Song.flac")));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Lrc_text_is_decoded_as_UTF8_UTF16_with_its_mark_or_the_Western_code_page()
    {
        Assert.Equal("Café", LrcFile.Decode(Encoding.UTF8.GetBytes("Café")));
        Assert.Equal("Café", LrcFile.Decode([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("Café")]));
        Assert.Equal("Café", LrcFile.Decode([0xFF, 0xFE, .. Encoding.Unicode.GetBytes("Café")]));
        Assert.Equal("Café", LrcFile.Decode([0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes("Café")]));
        Assert.Equal("Café “quoted”", LrcFile.Decode([.. "Caf"u8, 0xE9, 0x20, 0x93, .. "quoted"u8, 0x94]));
    }

    // --------------------------------------------------------------- LRCLIB

    private static LrcLibRecord Record(long id, string artist, string title, double duration = 200,
        string? synced = null, string? plain = null, bool instrumental = false) =>
        new(id, title, artist, "Album", duration, instrumental, plain, synced);

    [Fact]
    public void A_match_needs_the_artist_the_title_and_about_the_length()
    {
        LrcLibRecord[] records =
        [
            Record(1, "Someone Else", "Song", synced: "[00:01.00]x"),
            Record(2, "The Band", "Song (Live)", duration: 260, synced: "[00:01.00]x"),
            Record(3, "The Band", "Song", plain: "words"),
            Record(4, "Band", "Song - 2011 Remaster", duration: 201.5, synced: "[00:01.00]x"),
        ];
        // Timed over plain; "The" and "(Remastered)" don't matter; the live version is too long.
        Assert.Equal(4, LrcLibMatch.Pick(records, "The Band", null, "Song (Remastered)", 200_000)?.Id);
        Assert.Equal(3, LrcLibMatch.Pick(records.Take(3), "The Band", null, "Song", 200_000)?.Id);
        Assert.Null(LrcLibMatch.Pick(records, "Nobody", null, "Song", 200_000));
        Assert.Null(LrcLibMatch.Pick(records, "", "", "Song", 200_000));
        // The album artist counts, as in the Genius window.
        Assert.Equal(4, LrcLibMatch.Pick(records, "", "Band", "Song", 200_000)?.Id);
    }

    [Fact]
    public void LRCLIB_answers_are_read_loosely()
    {
        using var doc = JsonDocument.Parse("""
            {"id":7,"trackName":"Song","artistName":"Band","albumName":"Album","duration":201.0,"instrumental":false,
             "plainLyrics":"Words","syncedLyrics":null,"extra":1}
            """);
        Assert.Equal(Record(7, "Band", "Song", duration: 201, plain: "Words"), LrcLibJson.Record(doc.RootElement));
        using var notFound = JsonDocument.Parse("""{"code":404}""");
        Assert.Null(LrcLibJson.Record(notFound.RootElement));
        using var empty = JsonDocument.Parse("[]");
        Assert.Empty(LrcLibJson.Records(empty.RootElement)!);
    }

    /// <summary>LRCLIB as a function of the path (decoded, without the base) to an answer; counts every request.</summary>
    private sealed class FakeLrcLib(Func<string, (HttpStatusCode Status, string Body)> answer) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = Uri.UnescapeDataString(request.RequestUri!.PathAndQuery)["/api/".Length..];
            lock (Asked)
                Asked.Add(path);
            var (status, body) = answer(path);
            if (status == 0)
                throw new HttpRequestException("No such host is known.");
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static string Json(long id, string artist, string title, double duration, string? synced, string? plain, bool instrumental = false)
    {
        static string Q(string? s) => s is null ? "null" : JsonSerializer.Serialize(s);
        return $$"""{"id":{{id}},"trackName":{{Q(title)}},"artistName":{{Q(artist)}},"albumName":"Album","duration":{{duration.ToString(System.Globalization.CultureInfo.InvariantCulture)}},"instrumental":{{(instrumental ? "true" : "false")}},"plainLyrics":{{Q(plain)}},"syncedLyrics":{{Q(synced)}}}""";
    }

    private static readonly (HttpStatusCode, string) NotFound =
        (HttpStatusCode.NotFound, """{"code":404,"name":"TrackNotFound","message":"Failed to find specified track"}""");

    private static (OnlineLyrics Online, FakeLrcLib Fake) Online(Func<string, (HttpStatusCode, string)> answer)
    {
        var fake = new FakeLrcLib(answer);
        return (new OnlineLyrics(new LrcLibClient(new HttpClient(fake))), fake);
    }

    [Fact]
    public async Task The_song_under_its_exact_names_is_taken_when_it_is_timed_and_kept_for_the_run()
    {
        var (online, fake) = Online(path => path.StartsWith("get?")
            ? (HttpStatusCode.OK, Json(1, "Band", "Song", 200, "[00:01.00]One\n[00:02.00]Two", "One\nTwo"))
            : (HttpStatusCode.OK, "[]"));

        var found = await online.FindAsync("Band", "Band", "Song", "Album", 200_400, CancellationToken.None);
        Assert.True(found.Lyrics!.Synced);
        Assert.Equal(LyricsSource.LrcLib, found.Lyrics.Source);
        Assert.Equal(["One", "Two"], found.Lyrics.Lines.Select(l => l.Text));
        Assert.Equal(["get?track_name=Song&artist_name=Band&album_name=Album&duration=200"], fake.Asked);

        await online.FindAsync("Band", "Band", "Song", "Album", 200_400, CancellationToken.None);
        Assert.Single(fake.Asked);
    }

    [Fact]
    public async Task With_no_song_under_its_exact_names_the_search_finds_it()
    {
        var (online, fake) = Online(path => path.StartsWith("get?")
            ? NotFound
            : (HttpStatusCode.OK, "[" + Json(5, "Other", "Song", 200, "[00:01.00]No", null) + "," + Json(6, "Band", "Song", 199, "[00:01.00]Yes", null) + "]"));

        var found = await online.FindAsync("Band", null, "Song (Remastered)", "Album", 200_000, CancellationToken.None);
        Assert.Equal("Yes", Assert.Single(found.Lyrics!.Lines).Text);
        Assert.Equal("search?track_name=Song&artist_name=Band", fake.Asked[1]);
    }

    [Fact]
    public async Task Plain_lyrics_under_the_exact_names_are_kept_when_the_search_has_nothing_timed()
    {
        var (online, fake) = Online(path => path.StartsWith("get?")
            ? (HttpStatusCode.OK, Json(1, "Band", "Song", 200, null, "Just words"))
            : (HttpStatusCode.OK, "[]"));

        var found = await online.FindAsync("Band", null, "Song", "Album", 200_000, CancellationToken.None);
        Assert.False(found.Lyrics!.Synced);
        Assert.Equal(2, fake.Asked.Count);
    }

    [Fact]
    public async Task An_instrumental_says_so_and_nothing_found_is_kept_as_nothing()
    {
        var (instrumental, _) = Online(path => path.StartsWith("get?")
            ? (HttpStatusCode.OK, Json(1, "Band", "Song", 200, null, null, instrumental: true))
            : (HttpStatusCode.OK, "[]"));
        var found = await instrumental.FindAsync("Band", null, "Song", "Album", 200_000, CancellationToken.None);
        Assert.Null(found.Lyrics);
        Assert.True(found.Instrumental);

        var (online, fake) = Online(path => path.StartsWith("get?") ? NotFound : (HttpStatusCode.OK, "[]"));
        Assert.Equal(OnlineFind.None, await online.FindAsync("Band", null, "Song", "Album", 200_000, CancellationToken.None));
        await online.FindAsync("Band", null, "Song", "Album", 200_000, CancellationToken.None);
        Assert.Equal(2, fake.Asked.Count);
    }

    [Fact]
    public async Task No_album_or_length_skips_the_exact_ask_and_no_artist_or_title_asks_nothing()
    {
        var (online, fake) = Online(_ => (HttpStatusCode.OK, "[]"));
        await online.FindAsync("Band", null, "Song", "", 200_000, CancellationToken.None);
        await online.FindAsync("Band", null, "Song", "Album", 0, CancellationToken.None);
        Assert.All(fake.Asked, a => Assert.StartsWith("search?", a));
        Assert.Equal(OnlineFind.None, await online.FindAsync("", "", "Song", "Album", 200_000, CancellationToken.None));
        Assert.Equal(OnlineFind.None, await online.FindAsync("Band", null, "  ", "Album", 200_000, CancellationToken.None));
        Assert.Equal(2, fake.Asked.Count);
    }

    [Fact]
    public async Task Failures_say_why_and_are_not_kept()
    {
        var fail = true;
        var (online, _) = Online(_ => fail ? (0, "") : (HttpStatusCode.OK, Json(1, "Band", "Song", 200, "[00:01.00]One", null)));
        var ex = await Assert.ThrowsAsync<LyricsException>(() => online.FindAsync("Band", null, "Song", "Album", 200_000, CancellationToken.None));
        Assert.Equal("LRCLIB can't be reached. Check the internet connection.", ex.Message);
        fail = false;
        Assert.True((await online.FindAsync("Band", null, "Song", "Album", 200_000, CancellationToken.None)).Lyrics!.Synced);

        var server = new LrcLibClient(new HttpClient(new FakeLrcLib(_ => (HttpStatusCode.InternalServerError, """{"message":"Something broke."}"""))));
        Assert.Equal("LRCLIB answered HTTP 500: Something broke",
            (await Assert.ThrowsAsync<LyricsException>(() => server.SearchAsync("Band", "Song", CancellationToken.None))).Message);
        var page = new LrcLibClient(new HttpClient(new FakeLrcLib(_ => (HttpStatusCode.OK, "<html>blocked</html>"))));
        Assert.Equal("LRCLIB answered in a way AudioFool doesn't recognise.",
            (await Assert.ThrowsAsync<LyricsException>(() => page.SearchAsync("Band", "Song", CancellationToken.None))).Message);
    }
}
