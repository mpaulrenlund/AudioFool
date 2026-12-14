using System.Net;
using System.Text;
using System.Text.Json;
using AudioFool.Core.Genius;
using AudioFool.Core.YouTube;

namespace AudioFool.Core.Tests;

/// <summary>
/// The YouTube comments last in the Genius window (2026-12-14), ported from the
/// phone's YouTubeTest. The answers below are made up in the YouTube Data API's shape
/// (its error shape as YouTube sent it for a made-up key, 2026-12-09); no one's
/// comments are copied.
/// </summary>
public class YouTubeTests
{
    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;

    private const string Key = "AIza" + "A1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6-_q";

    // --------------------------------------------------------- the video

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=1uYWYWPc9HU")]
    [InlineData("http://www.youtube.com/watch?v=1uYWYWPc9HU")]
    [InlineData("https://m.youtube.com/watch?v=1uYWYWPc9HU")]
    [InlineData("https://music.youtube.com/watch?v=1uYWYWPc9HU")]
    [InlineData("https://youtu.be/1uYWYWPc9HU")]
    [InlineData("https://youtu.be/1uYWYWPc9HU?t=42")]
    [InlineData("https://www.youtube.com/embed/1uYWYWPc9HU")]
    [InlineData("https://www.youtube.com/shorts/1uYWYWPc9HU")]
    [InlineData("https://www.youtube.com/live/1uYWYWPc9HU")]
    [InlineData(" https://www.youtube.com/watch?v=1uYWYWPc9HU ")]
    public void IdOf_reads_the_video_from_every_kind_of_YouTube_address(string url) =>
        Assert.Equal("1uYWYWPc9HU", YouTubeVideo.IdOf(url));

    [Fact]
    public void IdOf_finds_v_among_other_parameters() =>
        Assert.Equal("Z-48u_uWMHY", YouTubeVideo.IdOf("https://www.youtube.com/watch?feature=share&v=Z-48u_uWMHY&t=10s"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a link")]
    [InlineData("https://vimeo.com/12345678901")]
    [InlineData("https://www.youtube.com/watch?v=short")]
    [InlineData("https://www.youtube.com/channel/UC1234567890")]
    [InlineData("https://www.youtube.com/playlist?list=PL1234567890")]
    [InlineData("https://notyoutube.com/watch?v=1uYWYWPc9HU")]
    [InlineData("ftp://www.youtube.com/watch?v=1uYWYWPc9HU")]
    public void IdOf_finds_nothing_in_other_addresses(string? url) => Assert.Null(YouTubeVideo.IdOf(url));

    [Theory]
    [InlineData(Key, true)]
    [InlineData("AIza" + "A1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6-_", false)]
    [InlineData("BIza" + "A1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6-_q", false)]
    [InlineData("<" + Key + ">", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_key_is_checked_by_its_shape(string? key, bool right) => Assert.Equal(right, YouTubeKey.LooksRight(key));

    // --------------------------------------------------------- picking

    private static YouTubeComment Comment(string author, long likes) => new(author, null, likes, "text");

    [Fact]
    public void MostLiked_takes_the_most_liked_ties_in_YouTube_order()
    {
        YouTubeComment[] top = [Comment("a", 5), Comment("b", 900), Comment("c", 5), Comment("d", 12), Comment("e", 0)];

        Assert.Equal(["b", "d", "a", "c", "e"], YouTubeTop.MostLiked(top).Select(c => c.Author));
        Assert.Equal(["b", "d"], YouTubeTop.MostLiked(top, 2).Select(c => c.Author));
    }

    [Fact]
    public void MostLiked_keeps_twenty_of_a_hundred()
    {
        var top = Enumerable.Range(1, 100).Select(i => Comment($"c{i}", i * 37 % 101)).ToList();

        var shown = YouTubeTop.MostLiked(top);
        Assert.Equal(YouTubeTop.Shown, shown.Count);
        Assert.Equal(top.OrderByDescending(c => c.Likes).Take(20), shown);
    }

    // --------------------------------------------------------- reading

    private const string Threads = """
        {"kind":"youtube#commentThreadListResponse","items":[
          {"snippet":{"topLevelComment":{"snippet":{"authorDisplayName":"@first","textDisplay":"Best song ever.\nSecond line.",
            "textOriginal":"Best song ever.\nSecond line.","likeCount":41203,"publishedAt":"2017-03-07T12:00:00Z"}},"totalReplyCount":12}},
          {"snippet":{"topLevelComment":{"snippet":{"authorDisplayName":"@second","textDisplay":"It&#39;s the bass at 2:41 &amp; the drums",
            "likeCount":7,"publishedAt":"not a date"}}}},
          {"snippet":{"topLevelComment":{"snippet":{"textDisplay":"  "}}}},
          {"snippet":{"topLevelComment":{"snippet":{"textOriginal":"Only the original."}}}},
          {"snippet":{}}
        ]}
        """;

    [Fact]
    public void Comments_read_author_date_likes_and_plain_text()
    {
        var comments = YouTubeJson.Comments(Json(Threads));

        Assert.Equal(3, comments.Count);
        Assert.Equal(new YouTubeComment("@first", new DateTimeOffset(2017, 3, 7, 12, 0, 0, TimeSpan.Zero), 41203, "Best song ever.\nSecond line."), comments[0]);
        Assert.Equal(new YouTubeComment("@second", null, 7, "It's the bass at 2:41 & the drums"), comments[1]);
        Assert.Equal(new YouTubeComment("Anonymous", null, 0, "Only the original."), comments[2]);
    }

    [Fact]
    public void Plain_turns_entities_back_into_characters_and_leaves_the_rest()
    {
        Assert.Equal("a & b < c > d \" e ' f ' g é", YouTubeJson.Plain("a &amp; b &lt; c &gt; d &quot; e &#39; f &apos; g &#xE9;"));
        Assert.Equal("&nbsp; and &#99999999; stay", YouTubeJson.Plain("&nbsp; and &#99999999; stay"));
        Assert.Null(YouTubeJson.Plain("   "));
    }

    private static string Failure(int status, string message, params string[] reasons) =>
        JsonSerializer.Serialize(new
        {
            error = new
            {
                code = status,
                message,
                errors = reasons.Where(r => char.IsLower(r[0])).Select(r => new { reason = r }),
                details = reasons.Where(r => char.IsUpper(r[0])).Select(r => new Dictionary<string, string> { ["@type"] = "type.googleapis.com/google.rpc.ErrorInfo", ["reason"] = r }),
            },
        });

    [Theory]
    [InlineData(400, "badRequest,API_KEY_INVALID", YouTubeProblem.Key, "YouTube didn't accept the key.")]
    [InlineData(403, "accessNotConfigured,SERVICE_DISABLED", YouTubeProblem.Key, "The YouTube Data API isn't turned on for the key's Google Cloud project.")]
    [InlineData(403, "forbidden,API_KEY_SERVICE_BLOCKED", YouTubeProblem.Key, "The key isn't allowed to use the YouTube Data API.")]
    [InlineData(403, "commentsDisabled", YouTubeProblem.CommentsOff, "Comments are turned off on this video.")]
    [InlineData(404, "videoNotFound", YouTubeProblem.NoVideo, "YouTube has no video at Genius's link.")]
    [InlineData(403, "quotaExceeded", YouTubeProblem.Quota, "The key's YouTube requests for today are used up.")]
    [InlineData(500, "backendError", YouTubeProblem.Other, "YouTube answered HTTP 500: Backend Error")]
    public void Errors_say_what_went_wrong_in_words(int status, string reasons, YouTubeProblem problem, string message)
    {
        var e = YouTubeJson.Error(status, Json(Failure(status, "Backend Error.", reasons.Split(','))));

        Assert.Equal(problem, e.Problem);
        Assert.Equal(message, e.Message);
    }

    [Fact]
    public void An_error_with_nothing_in_it_names_the_status()
    {
        var e = YouTubeJson.Error(503, Json("{}"));

        Assert.Equal(YouTubeProblem.Other, e.Problem);
        Assert.Equal("YouTube answered HTTP 503.", e.Message);
    }

    // --------------------------------------------------------- the client

    /// <summary>YouTube made up: an answer for each address; records the address and the key it was sent.</summary>
    private sealed class FakeYouTube(Func<string, (HttpStatusCode Status, string Body)> answer) : HttpMessageHandler
    {
        public bool Offline { get; set; }
        public List<(string Url, string? Key)> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsoluteUri;
            var key = request.Headers.TryGetValues("X-Goog-Api-Key", out var keys) ? keys.Single() : null;
            lock (Asked)
                Asked.Add((url, key));
            if (Offline)
                throw new HttpRequestException("No such host is known.");
            var (status, body) = answer(url);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    [Fact]
    public async Task Client_asks_for_a_hundred_top_comments_in_plain_text_the_key_in_the_header_only()
    {
        var fake = new FakeYouTube(_ => (HttpStatusCode.OK, Threads));

        var comments = await new YouTubeClient(new HttpClient(fake)).TopCommentsAsync("1uYWYWPc9HU", Key, CancellationToken.None);

        Assert.Equal(3, comments.Count);
        var (url, sent) = Assert.Single(fake.Asked);
        Assert.Equal("https://www.googleapis.com/youtube/v3/commentThreads?part=snippet&videoId=1uYWYWPc9HU&order=relevance&maxResults=100&textFormat=plainText", url);
        Assert.Equal(Key, sent);
        Assert.DoesNotContain(Key, url);
    }

    [Fact]
    public async Task Client_turns_failures_into_a_YouTubeException()
    {
        var blocked = await Assert.ThrowsAsync<YouTubeException>(() =>
            new YouTubeClient(new HttpClient(new FakeYouTube(_ => (HttpStatusCode.Forbidden, "<html>no</html>")))).TopCommentsAsync("1uYWYWPc9HU", Key, CancellationToken.None));
        Assert.Equal("YouTube answered HTTP 403 without a page AudioFool can read.", blocked.Message);

        var off = await Assert.ThrowsAsync<YouTubeException>(() =>
            new YouTubeClient(new HttpClient(new FakeYouTube(_ => (HttpStatusCode.Forbidden, Failure(403, "Off.", "commentsDisabled"))))).TopCommentsAsync("1uYWYWPc9HU", Key, CancellationToken.None));
        Assert.Equal(YouTubeProblem.CommentsOff, off.Problem);

        var offline = await Assert.ThrowsAsync<YouTubeException>(() =>
            new YouTubeClient(new HttpClient(new FakeYouTube(_ => default) { Offline = true })).TopCommentsAsync("1uYWYWPc9HU", Key, CancellationToken.None));
        Assert.Equal("YouTube can't be reached. Check the internet connection.", offline.Message);
        Assert.Equal(YouTubeProblem.Other, offline.Problem);
    }

    [Fact]
    public async Task CheckKey_asks_one_cheap_question_with_the_key()
    {
        var fake = new FakeYouTube(_ => (HttpStatusCode.OK, """{"items":[]}"""));
        await new YouTubeClient(new HttpClient(fake)).CheckKeyAsync(Key, CancellationToken.None);
        Assert.Equal("https://www.googleapis.com/youtube/v3/i18nLanguages?part=snippet&hl=en", Assert.Single(fake.Asked).Url);

        var bad = await Assert.ThrowsAsync<YouTubeException>(() =>
            new YouTubeClient(new HttpClient(new FakeYouTube(_ => (HttpStatusCode.BadRequest, Failure(400, "Bad.", "badRequest", "API_KEY_INVALID"))))).CheckKeyAsync(Key, CancellationToken.None));
        Assert.Equal(YouTubeProblem.Key, bad.Problem);
    }

    // --------------------------------------------------------- the lookup

    [Fact]
    public async Task Lookup_keeps_the_twenty_most_liked_for_the_run_and_never_keeps_a_failure()
    {
        var fail = true;
        var many = "{\"items\":[" + string.Join(",", Enumerable.Range(1, 30).Select(i =>
            "{\"snippet\":{\"topLevelComment\":{\"snippet\":{\"authorDisplayName\":\"c" + i + "\",\"textDisplay\":\"t\",\"likeCount\":" + i + "}}}}")) + "]}";
        var fake = new FakeYouTube(_ => fail ? (HttpStatusCode.ServiceUnavailable, "{}") : (HttpStatusCode.OK, many));
        var lookup = new YouTubeLookup(new YouTubeClient(new HttpClient(fake)));

        await Assert.ThrowsAsync<YouTubeException>(() => lookup.MostLikedAsync("1uYWYWPc9HU", Key, CancellationToken.None));
        fail = false;
        var top = await lookup.MostLikedAsync("1uYWYWPc9HU", Key, CancellationToken.None);
        Assert.Equal(Enumerable.Range(11, 20).Reverse().Select(i => $"c{i}"), top.Select(c => c.Author));

        Assert.Same(top, await lookup.MostLikedAsync("1uYWYWPc9HU", Key, CancellationToken.None));
        Assert.Equal(2, fake.Asked.Count);
    }

    // --------------------------------------------------------- Genius's link

    [Theory]
    [InlineData(""","youtube_url":"http://www.youtube.com/watch?v=1uYWYWPc9HU","media":[{"provider":"youtube","url":"https://youtu.be/other"}]""", "http://www.youtube.com/watch?v=1uYWYWPc9HU")]
    [InlineData(""","media":[{"provider":"spotify","url":"https://open.spotify.com/x"},{"provider":"youtube","url":"https://youtu.be/1uYWYWPc9HU"}]""", "https://youtu.be/1uYWYWPc9HU")]
    [InlineData(""","youtube_url":"","media":[]""", null)]
    [InlineData("", null)]
    public void Genius_song_gives_its_YouTube_video(string fields, string? expected)
    {
        var song = """{"song":{"id":1,"title":"T","primary_artist":{"name":"A"}""" + fields + "}}";

        Assert.Equal(expected, GeniusJson.Song(Json(song)).YouTubeUrl);
    }

    // --------------------------------------------------------- the setting

    [Fact]
    public void The_key_is_kept_encrypted_in_settings_and_read_back()
    {
        var dir = Path.Combine(Path.GetTempPath(), "AudioFool-YouTubeKey-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, """{"MusicFolders":["D:\\Music"]}""");
            var settings = Settings.AppSettings.Load(path, DateTime.UtcNow);
            settings.YouTubeApiKey = Key;
            settings.Save();

            var file = File.ReadAllText(path);
            Assert.DoesNotContain(Key, file);
            Assert.Contains("\"YouTubeApiKey\": \"dpapi:", file);
            Assert.Equal(Key, Settings.AppSettings.Load(path, DateTime.UtcNow).YouTubeApiKey);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
