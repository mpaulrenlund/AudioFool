using System.Net;
using System.Reflection;

namespace AudioFool.Core;

/// <summary>
/// The one way AudioFool's web clients are set up (cover search, Genius, LRCLIB,
/// Listening History's GitHub sync, the update check): compressed answers, a
/// connection renewed every five minutes, and a User-Agent naming the app and its
/// version, which MusicBrainz, LRCLIB and GitHub ask every client to send.
/// </summary>
public static class AppHttp
{
    /// <summary>"AudioFool/0.14.1 (personal music player; Windows)": the running app's version.</summary>
    public static string UserAgent { get; } =
        $"AudioFool/{Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "0.0.0"} (personal music player; Windows)";

    /// <summary>A client for the life of the app, with <see cref="UserAgent"/> on every request.</summary>
    public static HttpClient Create(TimeSpan timeout)
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        })
        {
            Timeout = timeout,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
    }
}
