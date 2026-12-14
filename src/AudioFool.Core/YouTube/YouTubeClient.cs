using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AudioFool.Core.YouTube;

/// <summary>
/// Reads a video's comments from the YouTube Data API v3 (<c>commentThreads</c>), with
/// the user's own key. The key goes in the <c>X-Goog-Api-Key</c> header, never in the
/// address, so no address AudioFool logs carries it. Each request costs 1 of the key's
/// 10,000 free units a day. Ported from the phone (2026-12-14).
/// </summary>
public sealed class YouTubeClient
{
    public const string BaseUrl = "https://www.googleapis.com/youtube/v3/";

    private static readonly HttpClient SharedHttp = AppHttp.Create(TimeSpan.FromSeconds(20));

    private readonly HttpClient _http;

    public YouTubeClient(HttpClient? http = null) => _http = http ?? SharedHttp;

    /// <summary>
    /// The video's top comments in YouTube's "Top comments" order (<see cref="YouTubeTop.Asked"/>
    /// of them, the most one request gives), as plain text.
    /// </summary>
    public async Task<IReadOnlyList<YouTubeComment>> TopCommentsAsync(string videoId, string key, CancellationToken ct)
    {
        using var doc = await GetAsync(
            $"commentThreads?part=snippet&videoId={Uri.EscapeDataString(videoId)}&order=relevance&maxResults={YouTubeTop.Asked}&textFormat=plainText",
            key, ct).ConfigureAwait(false);
        return YouTubeJson.Comments(doc.RootElement);
    }

    /// <summary>Asks YouTube something that costs 1 unit and needs no video, to learn whether <paramref name="key"/> works: Settings' check.</summary>
    public async Task CheckKeyAsync(string key, CancellationToken ct)
    {
        using var _ = await GetAsync("i18nLanguages?part=snippet&hl=en", key, ct).ConfigureAwait(false);
    }

    private async Task<JsonDocument> GetAsync(string path, string key, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + path);
        request.Headers.TryAddWithoutValidation("X-Goog-Api-Key", key);
        request.Headers.Accept.ParseAdd("application/json");

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new YouTubeException("YouTube can't be reached. Check the internet connection.", inner: ex);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new YouTubeException("YouTube didn't answer in time.");
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(body);
            }
            catch (JsonException)
            {
                throw new YouTubeException($"YouTube answered HTTP {(int)response.StatusCode} without a page AudioFool can read.");
            }

            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                doc.Dispose();
                throw new YouTubeException($"YouTube answered HTTP {(int)response.StatusCode} without a page AudioFool can read.");
            }

            if (!response.IsSuccessStatusCode)
            {
                var error = YouTubeJson.Error((int)response.StatusCode, doc.RootElement);
                doc.Dispose();
                throw error;
            }

            return doc;
        }
    }
}

/// <summary>
/// Reads the YouTube Data API's answers. A comment missing its text is skipped; any
/// other field missing is left empty, as Genius's are.
/// </summary>
public static partial class YouTubeJson
{
    /// <summary>The top-level comments of a <c>commentThreads</c> answer, in YouTube's order.</summary>
    public static IReadOnlyList<YouTubeComment> Comments(JsonElement doc)
    {
        List<YouTubeComment> comments = [];
        if (doc.ValueKind != JsonValueKind.Object || !doc.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            return comments;

        foreach (var item in items.EnumerateArray())
        {
            if (Obj(item, "snippet") is not { } thread || Obj(thread, "topLevelComment") is not { } top || Obj(top, "snippet") is not { } s)
                continue;
            if ((Text(s, "textDisplay") ?? Text(s, "textOriginal")) is not { } raw || Plain(raw) is not { } body)
                continue;

            DateTimeOffset? posted = Text(s, "publishedAt") is { } at
                && DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when)
                    ? when
                    : null;
            long likes = s.TryGetProperty("likeCount", out var l) && l.ValueKind == JsonValueKind.Number && l.TryGetInt64(out var n) ? n : 0;
            comments.Add(new YouTubeComment(Text(s, "authorDisplayName") ?? "Anonymous", posted, likes, body));
        }
        return comments;
    }

    /// <summary>
    /// A failed answer in words. Google names the cause twice: the old
    /// <c>errors[].reason</c> ("commentsDisabled", "quotaExceeded") and the newer
    /// <c>details[].reason</c> ("API_KEY_INVALID", "SERVICE_DISABLED"); both are read.
    /// </summary>
    public static YouTubeException Error(int status, JsonElement doc)
    {
        var error = Obj(doc, "error");
        HashSet<string> reasons = new(StringComparer.Ordinal);
        if (error is { } e)
        {
            foreach (var list in new[] { "errors", "details" })
            {
                if (!e.TryGetProperty(list, out var array) || array.ValueKind != JsonValueKind.Array)
                    continue;
                foreach (var entry in array.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.Object && Text(entry, "reason") is { } reason)
                        reasons.Add(reason);
                }
            }
        }
        var message = error is { } m ? Text(m, "message") : null;
        bool Has(params string[] names) => names.Any(reasons.Contains);

        if (Has("API_KEY_INVALID", "keyInvalid", "keyExpired", "API_KEY_EXPIRED"))
            return new YouTubeException("YouTube didn't accept the key.", YouTubeProblem.Key);
        if (Has("SERVICE_DISABLED", "accessNotConfigured"))
            return new YouTubeException("The YouTube Data API isn't turned on for the key's Google Cloud project.", YouTubeProblem.Key);
        if (Has("API_KEY_SERVICE_BLOCKED", "API_KEY_ANDROID_APP_BLOCKED", "API_KEY_HTTP_REFERRER_BLOCKED", "API_KEY_IP_ADDRESS_BLOCKED", "ipRefererBlocked"))
            return new YouTubeException("The key isn't allowed to use the YouTube Data API.", YouTubeProblem.Key);
        if (Has("commentsDisabled"))
            return new YouTubeException("Comments are turned off on this video.", YouTubeProblem.CommentsOff);
        if (Has("videoNotFound"))
            return new YouTubeException("YouTube has no video at Genius's link.", YouTubeProblem.NoVideo);
        if (Has("quotaExceeded", "dailyLimitExceeded", "RATE_LIMIT_EXCEEDED", "rateLimitExceeded"))
            return new YouTubeException("The key's YouTube requests for today are used up.", YouTubeProblem.Quota);
        return message is { Length: > 0 }
            ? new YouTubeException($"YouTube answered HTTP {status}: {message.TrimEnd('.')}")
            : new YouTubeException($"YouTube answered HTTP {status}.");
    }

    /// <summary>
    /// Plain text as asked for (<c>textFormat=plainText</c>), with the few HTML
    /// entities YouTube has been seen to leave in it anyway (<c>&amp;#39;</c>,
    /// <c>&amp;amp;</c>) turned back into characters. Null when nothing is left.
    /// </summary>
    public static string? Plain(string text)
    {
        var plain = Entity().Replace(text, m =>
        {
            var name = m.Groups[1].Value;
            string? c = name switch
            {
                ['#', 'x' or 'X', .. var hex] => int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h) ? CodePoint(h) : null,
                ['#', .. var dec] => int.TryParse(dec, NumberStyles.None, CultureInfo.InvariantCulture, out var d) ? CodePoint(d) : null,
                "amp" => "&",
                "lt" => "<",
                "gt" => ">",
                "quot" => "\"",
                "apos" => "'",
                _ => null,
            };
            return c ?? m.Value;
        }).Trim();
        return plain.Length > 0 ? plain : null;
    }

    [GeneratedRegex("&(#[0-9]{1,7}|#[xX][0-9a-fA-F]{1,6}|amp|lt|gt|quot|apos);")]
    private static partial Regex Entity();

    private static string? CodePoint(int n) =>
        n is >= 0 and <= 0x10FFFF and not (>= 0xD800 and <= 0xDFFF) ? char.ConvertFromUtf32(n) : null;

    private static JsonElement? Obj(JsonElement e, string property) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;

    private static string? Text(JsonElement e, string property) =>
        e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String && v.GetString()?.Trim() is { Length: > 0 } s
            ? s
            : null;
}

/// <summary>
/// A video's most-liked comments, kept for the run by video, so opening the same song
/// again asks YouTube nothing. Nothing is saved to disk, and a failure is never kept.
/// </summary>
public sealed class YouTubeLookup(YouTubeClient client)
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<YouTubeComment>> _tops = new(StringComparer.Ordinal);

    public YouTubeClient Client { get; } = client;

    /// <summary>The <see cref="YouTubeTop.Shown"/> most-liked of the video's top comments.</summary>
    public async Task<IReadOnlyList<YouTubeComment>> MostLikedAsync(string videoId, string key, CancellationToken ct)
    {
        if (_tops.TryGetValue(videoId, out var known))
            return known;
        var top = YouTubeTop.MostLiked(await Client.TopCommentsAsync(videoId, key, ct).ConfigureAwait(false));
        _tops[videoId] = top;
        return top;
    }
}
