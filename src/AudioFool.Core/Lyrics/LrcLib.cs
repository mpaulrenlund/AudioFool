using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using AudioFool.Core.Genius;
using AudioFool.Core.History;

namespace AudioFool.Core.Lyrics;

/// <summary>Why lyrics couldn't be looked up, in words the Lyrics window shows.</summary>
public sealed class LyricsException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// One of LRCLIB's songs: its names, its length in seconds, and its lyrics, timed
/// (<see cref="Synced"/>, LRC) and plain. <see cref="Instrumental"/> when LRCLIB
/// lists it as having none.
/// </summary>
public sealed record LrcLibRecord(
    long Id, string Title, string Artist, string Album, double DurationSeconds,
    bool Instrumental, string? Plain, string? Synced);

/// <summary>
/// LRCLIB (lrclib.net): a free, open database of lyrics, most of them timed, with
/// no key or account. It is told the song's artist, title, album and length, as
/// the Genius window tells Genius the artist and title. The phone's, ported.
/// </summary>
public sealed class LrcLibClient
{
    public const string BaseUrl = "https://lrclib.net/api/";

    // LRCLIB asks every app to name itself.
    private const string UserAgent = "AudioFool/1.0 (personal music player; Windows)";

    private static readonly HttpClient SharedHttp = CreateClient();

    private readonly HttpClient _http;

    public LrcLibClient(HttpClient? http = null) => _http = http ?? SharedHttp;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        })
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }

    /// <summary>
    /// The song LRCLIB holds under exactly these names, within 2 s of
    /// <paramref name="durationSeconds"/> (LRCLIB's own rule), or null when it holds none.
    /// </summary>
    public Task<LrcLibRecord?> GetAsync(string artist, string title, string album, long durationSeconds, CancellationToken ct) =>
        RequestAsync(
            $"get?track_name={Escape(title)}&artist_name={Escape(artist)}&album_name={Escape(album)}&duration={durationSeconds}",
            notFoundIsNull: true, LrcLibJson.Record, ct);

    /// <summary>LRCLIB's search by title and artist, best first.</summary>
    public async Task<IReadOnlyList<LrcLibRecord>> SearchAsync(string artist, string title, CancellationToken ct) =>
        await RequestAsync($"search?track_name={Escape(title)}&artist_name={Escape(artist)}",
            notFoundIsNull: false, LrcLibJson.Records, ct).ConfigureAwait(false) ?? [];

    private static string Escape(string text) => Uri.EscapeDataString(text);

    private async Task<T?> RequestAsync<T>(string path, bool notFoundIsNull, Func<JsonElement, T?> read, CancellationToken ct)
        where T : class
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.GetAsync(BaseUrl + path, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new LyricsException("LRCLIB can't be reached. Check the internet connection.", ex);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new LyricsException("LRCLIB didn't answer in time.");
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound && notFoundIsNull)
                return null;

            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            JsonDocument? doc = null;
            try
            {
                doc = JsonDocument.Parse(body);
            }
            catch (JsonException)
            {
            }

            using (doc)
            {
                if (!response.IsSuccessStatusCode)
                {
                    var message = doc?.RootElement is { ValueKind: JsonValueKind.Object } root
                        && root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String
                            ? m.GetString()
                            : null;
                    throw new LyricsException(message is { Length: > 0 }
                        ? $"LRCLIB answered HTTP {(int)response.StatusCode}: {message.TrimEnd('.')}"
                        : $"LRCLIB answered HTTP {(int)response.StatusCode}.");
                }

                if (doc is null || doc.RootElement.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)
                    || read(doc.RootElement) is not { } result)
                    throw new LyricsException("LRCLIB answered in a way AudioFool doesn't recognise.");
                return result;
            }
        }
    }
}

/// <summary>LRCLIB's answers, read loosely: a field missing or of another type is left empty, not a failure.</summary>
public static class LrcLibJson
{
    /// <summary>One song, as <c>get</c> answers; null when it isn't one.</summary>
    public static LrcLibRecord? Record(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object
            || !e.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out var idValue))
            return null;

        string? Text(string key) =>
            e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        return new LrcLibRecord(
            idValue,
            Text("trackName") ?? "",
            Text("artistName") ?? "",
            Text("albumName") ?? "",
            e.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0,
            e.TryGetProperty("instrumental", out var i) && i.ValueKind == JsonValueKind.True,
            Text("plainLyrics") is { } plain && !string.IsNullOrWhiteSpace(plain) ? plain : null,
            Text("syncedLyrics") is { } synced && !string.IsNullOrWhiteSpace(synced) ? synced : null);
    }

    /// <summary>The songs <c>search</c> answers with; null when the answer isn't a list.</summary>
    public static IReadOnlyList<LrcLibRecord>? Records(JsonElement e) =>
        e.ValueKind == JsonValueKind.Array ? [.. e.EnumerateArray().Select(Record).OfType<LrcLibRecord>()] : null;
}

/// <summary>What LRCLIB has for a song: its lyrics, or none; <see cref="Instrumental"/> when LRCLIB says it has no words.</summary>
public sealed record OnlineFind(SongLyrics? Lyrics, bool Instrumental = false)
{
    public static readonly OnlineFind None = new((SongLyrics?)null);
}

/// <summary>
/// Which of LRCLIB's songs is the library's: the artist and the title compared
/// loosely, as the Genius window compares them (<see cref="GeniusMatch"/>: case,
/// accents, punctuation, "&amp;"/"and", a leading "The", a title's "(Remastered)"),
/// and the length within <see cref="DurationSlackSeconds"/> where both are known,
/// so a live or extended version isn't taken for the album's.
/// </summary>
public static class LrcLibMatch
{
    public const double DurationSlackSeconds = 3.0;

    /// <summary>The best of <paramref name="records"/> that is this song: timed lyrics over plain, plain over an instrumental's none.</summary>
    public static LrcLibRecord? Pick(IEnumerable<LrcLibRecord> records, string? artist, string? albumArtist, string? title, long durationMs)
    {
        var ours = GeniusMatch.ArtistKeys(artist).Concat(GeniusMatch.ArtistKeys(albumArtist)).ToHashSet(StringComparer.Ordinal);
        var titles = TitleKeys(title).ToHashSet(StringComparer.Ordinal);
        if (ours.Count == 0 || titles.Count == 0)
            return null;

        var seconds = durationMs / 1000.0;
        var matches = records.Where(r =>
            GeniusMatch.ArtistKeys(r.Artist).Any(ours.Contains)
            && TitleKeys(r.Title).Any(titles.Contains)
            && (seconds <= 0 || r.DurationSeconds <= 0 || Math.Abs(r.DurationSeconds - seconds) <= DurationSlackSeconds)).ToList();

        return matches.FirstOrDefault(r => r.Synced is not null)
            ?? matches.FirstOrDefault(r => r.Plain is not null)
            ?? matches.FirstOrDefault(r => r.Instrumental);
    }

    private static IEnumerable<string> TitleKeys(string? title)
    {
        var whole = ListeningMatch.Key(title);
        if (whole.Length == 0)
            yield break;
        yield return whole;
        var clean = ListeningMatch.Key(GeniusMatch.CleanTitle(title));
        if (clean.Length > 0 && clean != whole)
            yield return clean;
    }
}

/// <summary>
/// Finds a library song's lyrics on LRCLIB, keeping what it found (or that it
/// found nothing) until AudioFool closes, so the same song again asks LRCLIB
/// nothing. Nothing is saved to disk, and a failed request is never kept: the
/// next try asks again. As <see cref="GeniusLookup"/> keeps Genius's.
/// </summary>
public sealed class OnlineLyrics(LrcLibClient client)
{
    private readonly ConcurrentDictionary<string, OnlineFind> _found = new(StringComparer.Ordinal);

    /// <summary>
    /// The song's lyrics: LRCLIB's song under exactly these names and this length
    /// first; when that has no timed lyrics (or there is none), LRCLIB's search by
    /// artist and title, its best match (<see cref="LrcLibMatch"/>). A song with no
    /// title or no artist isn't looked up.
    /// </summary>
    public async Task<OnlineFind> FindAsync(string? artist, string? albumArtist, string? title, string? album, long durationMs, CancellationToken ct)
    {
        var searchArtist = GeniusMatch.SearchArtist(string.IsNullOrWhiteSpace(artist) ? albumArtist : artist);
        var cleanTitle = GeniusMatch.CleanTitle(title);
        if (searchArtist.Length == 0 || cleanTitle.Length == 0)
            return OnlineFind.None;

        var key = string.Join("\n", new[] { artist, albumArtist, title, album }.Select(ListeningMatch.Key)) + $"\n{durationMs / 1000}";
        if (_found.TryGetValue(key, out var known))
            return known;

        LrcLibRecord? exact = null;
        if (!string.IsNullOrWhiteSpace(album) && durationMs > 0)
        {
            var exactArtist = string.IsNullOrWhiteSpace(artist) ? searchArtist : artist.Trim();
            exact = await client.GetAsync(exactArtist, (title ?? "").Trim(), album.Trim(),
                (long)Math.Round(durationMs / 1000.0, MidpointRounding.AwayFromZero), ct).ConfigureAwait(false);
        }

        LrcLibRecord? best;
        if (exact?.Synced is not null)
        {
            best = exact;
        }
        else
        {
            var searched = LrcLibMatch.Pick(await client.SearchAsync(searchArtist, cleanTitle, ct).ConfigureAwait(false),
                artist, albumArtist, title, durationMs);
            best = searched?.Synced is not null ? searched
                : exact is not null && (exact.Plain is not null || exact.Instrumental) ? exact
                : searched ?? exact;
        }

        var result = best is null ? OnlineFind.None : ToFind(best);
        _found[key] = result;
        return result;
    }

    private static OnlineFind ToFind(LrcLibRecord r)
    {
        var lyrics = (r.Synced is { } synced && Lrc.Parse(synced, LyricsSource.LrcLib) is { Synced: true } timed ? timed : null)
            ?? (r.Plain is { } plain ? Lrc.Parse(plain, LyricsSource.LrcLib) : null);
        return new OnlineFind(lyrics, Instrumental: lyrics is null && r.Instrumental);
    }
}
