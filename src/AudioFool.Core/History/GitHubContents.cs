using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AudioFool.Core.History;

/// <summary>A file in a repository folder, as GitHub lists it.</summary>
public sealed record RemoteFile(string Name, string Sha);

/// <summary>Why a GitHub call failed, worded for the user. <see cref="Status"/> is the HTTP status, 0 when none came back.</summary>
public sealed class GitHubException(int status, string message, Exception? inner = null) : Exception(message, inner)
{
    public int Status { get; } = status;

    /// <summary>The token is wrong, expired, or can't see the repository.</summary>
    public bool IsAuthFailure => Status is 401 or 403;

    /// <summary>Someone else changed the file since it was read: read it again and retry.</summary>
    public bool IsConflict => Status is 409 or 422;
}

/// <summary>
/// The few calls of GitHub's contents API Listening History needs, on a private
/// repository of the user's, with a fine-grained token limited to that one
/// repository (Contents: read and write). List a folder, read a file, write one.
/// </summary>
public sealed partial class GitHubContents
{
    private const string UserAgent = "AudioFool/1.0 (personal music player)";
    private static readonly HttpClient SharedHttp = CreateClient();

    private readonly HttpClient _http;
    private readonly string _repo;
    private readonly string _token;

    /// <param name="repo">"owner/name".</param>
    public GitHubContents(string repo, string token, HttpClient? http = null)
    {
        if (!IsRepoName(repo))
            throw new ArgumentException("Not a repository name of the form owner/name.", nameof(repo));

        _repo = repo.Trim();
        _token = token.Trim();
        _http = http ?? SharedHttp;
    }

    public static bool IsRepoName(string? repo) => repo is not null && RepoPattern().IsMatch(repo.Trim());

    /// <summary>
    /// "owner/name" from what the user typed or pasted: the name itself, or the
    /// repository's address ("https://github.com/owner/name", with or without
    /// ".git" or a trailing slash). Null when it is neither.
    /// </summary>
    public static string? RepoFromInput(string? input)
    {
        var text = input?.Trim() ?? "";
        foreach (var prefix in new[] { "https://github.com/", "http://github.com/", "github.com/" })
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                text = text[prefix.Length..];

        text = text.TrimEnd('/');
        if (text.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            text = text[..^4];

        return IsRepoName(text) ? text : null;
    }

    [GeneratedRegex(@"^[A-Za-z0-9-]+/[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex RepoPattern();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
        return client;
    }

    /// <summary>The files in a folder; none when the folder (or the whole repository) is still empty.</summary>
    public async Task<IReadOnlyList<RemoteFile>> ListAsync(string folder, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Get, Url(folder), "application/vnd.github+json", null, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return [];
        await ThrowIfFailedAsync(response, ct);

        var items = await ReadJsonAsync<List<Item>>(response, ct) ?? [];
        return [.. items.Where(i => i.Type == "file" && i.Name is not null && i.Sha is not null)
                        .Select(i => new RemoteFile(i.Name!, i.Sha!))];
    }

    /// <summary>A file's bytes, as stored.</summary>
    public async Task<byte[]> GetAsync(string path, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Get, Url(path), "application/vnd.github.raw+json", null, ct);
        await ThrowIfFailedAsync(response, ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    /// <summary>
    /// Writes a file: a new one when <paramref name="sha"/> is null, otherwise over
    /// the version with that sha (a conflict if it has changed since). Returns the
    /// new version's sha.
    /// </summary>
    public async Task<string> PutAsync(string path, byte[] content, string? sha, string message, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new PutBody(message, Convert.ToBase64String(content), sha), BodyOptions);
        using var request = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await SendAsync(HttpMethod.Put, Url(path), "application/vnd.github+json", request, ct);
        await ThrowIfFailedAsync(response, ct);

        var answer = await ReadJsonAsync<PutAnswer>(response, ct);
        return answer?.Content?.Sha ?? throw new GitHubException((int)response.StatusCode, "GitHub saved the file but didn't say how.");
    }

    /// <summary>
    /// The sha git gives these bytes as a file (a blob), which is the sha GitHub
    /// lists: equal shas mean equal files, with nothing downloaded.
    /// </summary>
    public static string BlobSha(byte[] content)
    {
        var header = Encoding.ASCII.GetBytes($"blob {content.Length}\0");
        var all = new byte[header.Length + content.Length];
        header.CopyTo(all, 0);
        content.CopyTo(all, header.Length);
        return Convert.ToHexStringLower(SHA1.HashData(all));
    }

    private string Url(string path) =>
        $"https://api.github.com/repos/{_repo}/contents/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}";

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string accept, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        request.Headers.Accept.ParseAdd(accept);
        request.Headers.UserAgent.ParseAdd(UserAgent);
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

        try
        {
            return await _http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new GitHubException(0, "GitHub can't be reached. Check the internet connection.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new GitHubException(0, "GitHub didn't answer in time.", ex);
        }
    }

    private static async Task ThrowIfFailedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
            return;

        var status = (int)response.StatusCode;
        throw new GitHubException(status, status switch
        {
            401 => "GitHub didn't accept the token. It may have expired: make a new one.",
            403 => await IsRateLimitedAsync(response, ct)
                ? "GitHub asked AudioFool to slow down. It tries again later."
                : "The token can't write to that repository. Give it Contents: read and write.",
            404 => "GitHub can't find that repository. Check its name, and that the token can see it.",
            409 or 422 => "The file changed on GitHub meanwhile. It's read again on the next sync.",
            _ => $"GitHub answered HTTP {status}.",
        });
    }

    private static async Task<bool> IsRateLimitedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.Headers.TryGetValues("x-ratelimit-remaining", out var left) && left.FirstOrDefault() == "0")
            return true;
        var text = await response.Content.ReadAsStringAsync(ct);
        return text.Contains("rate limit", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<T?> ReadJsonAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(BodyOptions, ct);
        }
        catch (JsonException ex)
        {
            throw new GitHubException((int)response.StatusCode, "GitHub answered with something other than JSON.", ex);
        }
    }

    private static readonly JsonSerializerOptions BodyOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed record Item(string? Name, string? Sha, string? Type);
    private sealed record PutBody(string Message, string Content, string? Sha);
    private sealed record PutAnswer(PutAnswerContent? Content);
    private sealed record PutAnswerContent(string? Sha);
}
