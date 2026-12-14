using AudioFool.Core.History;
using AudioFool.Core.Library;

// spotify-import --dir <export folder> --repo owner/name [--library <library.json>] [--dry-run]
//
// Puts a Spotify Extended Streaming History export into Listening History
// (2026-12-14): reads every Streaming_History_Audio_*.json in the folder and the
// listens already in the repository, turns every song stream of a second or more
// that no other device holds into a "spotify" listen (SpotifyImport), and uploads
// the spotify-<month>.json files. The desktop and the phones take them in at
// their next sync. Running it again gives the same listens, so nothing doubles.
// The token comes from the AF_GITHUB_TOKEN environment variable, never the
// command line.

string? Arg(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();

var dir = Arg("--dir");
var repo = Arg("--repo");
var token = Environment.GetEnvironmentVariable("AF_GITHUB_TOKEN");
var dryRun = args.Contains("--dry-run");
if (dir is null || !Directory.Exists(dir) || repo is null || !GitHubContents.IsRepoName(repo) || string.IsNullOrWhiteSpace(token))
{
    Console.Error.WriteLine("usage: spotify-import --dir <export folder> --repo owner/name [--library <library.json>] [--dry-run]; token in AF_GITHUB_TOKEN");
    return 2;
}

var files = Directory.GetFiles(dir, "Streaming_History_Audio_*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList();
if (files.Count == 0)
{
    Console.Error.WriteLine($"no Streaming_History_Audio_*.json in {dir}");
    return 2;
}

var streams = files.SelectMany(f => SpotifyImport.ParseJson(File.ReadAllText(f))).ToList();
Console.WriteLine($"export: {files.Count} files, {streams.Count:N0} song streams, {streams.Min(s => s.EndedAt):yyyy-MM-dd} to {streams.Max(s => s.EndedAt):yyyy-MM-dd HH:mm} UTC");
var cache = LibraryCache.Load(Arg("--library"));
var library = cache?.Tracks ?? [];
Console.WriteLine($"library: {library.Count:N0} tracks{(cache is null ? " (none found: no lengths)" : "")}");

// A scratch copy of the repository's listens: what AudioFool recorded, Last.fm's, and any earlier import.
var scratch = Path.Combine(Path.GetTempPath(), "spotify-import-" + Guid.NewGuid().ToString("N")[..8]);
var log = ListenLog.Load(Path.Combine(scratch, "listens"), DateTime.UtcNow);
var sync = new ListenSync(log, new GitHubContents(repo, token), Path.Combine(scratch, "sync.json"));
await sync.SyncAsync(DateTimeOffset.UtcNow, CancellationToken.None);
var before = log.All();
foreach (var device in before.GroupBy(l => l.Device).OrderBy(g => g.Key))
    Console.WriteLine($"repository: {device.Key}: {device.Count():N0} listens");

var listens = SpotifyImport.ToListens(streams, library, before);
var keys = before.Select(l => l.Key).ToHashSet();
var already = listens.Count(l => keys.Contains(l.Key));
var recorded = streams.Count(s => s.MsPlayed >= ListenRules.MinimumRecordedMs);
var match = new ListeningMatch(library);
var plays = listens.Where(l => l.IsPlay).ToList();
var known = plays.Count(l => match.Song(l.Artist, l.Title) is not null);
Console.WriteLine($"import: {listens.Count:N0} listens ({streams.Count - recorded:N0} streams under a second left out, "
    + $"{recorded - listens.Count:N0} already in the record from another device, {already:N0} imported before); "
    + $"{plays.Count:N0} plays ({known:N0} in the library), {listens.Sum(l => l.HeardMs) / 60_000:N0} minutes");
foreach (var year in listens.GroupBy(l => l.StartedAt.ToLocalTime().Year).OrderBy(g => g.Key))
    Console.WriteLine($"  {year.Key}: {year.Count(),7:N0} listens, {year.Count(l => l.IsPlay),6:N0} plays, {year.Sum(l => l.HeardMs) / 60_000,7:N0} min");
Console.WriteLine($"  {listens.GroupBy(ListenLog.FileNameFor).Count()} month files");

if (dryRun)
{
    Console.WriteLine("dry run: nothing uploaded");
    return 0;
}

foreach (var l in listens)
    log.Add(l);
var result = await sync.SyncAsync(DateTimeOffset.UtcNow, CancellationToken.None);
Console.WriteLine($"uploaded {result.Uploaded} files");
return 0;
