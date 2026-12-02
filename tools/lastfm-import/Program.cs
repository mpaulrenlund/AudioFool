using AudioFool.Core.History;
using AudioFool.Core.Library;

// lastfm-import --csv <export.csv> --repo owner/name [--library <library.json>] [--dry-run | --replace]
//
// Puts a Last.fm export into Listening History (2026-12-02): reads the listens
// already in the repository, turns every scrobble AudioFool didn't record itself
// into a "lastfm" listen (LastFmImport), and uploads the lastfm-<month>.json files.
// The desktop and the phone take them in at their next sync. Running it again
// with a newer export adds only what is new. The token comes from the
// AF_GITHUB_TOKEN environment variable, never the command line.

string? Arg(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();

var csvPath = Arg("--csv");
var repo = Arg("--repo");
var token = Environment.GetEnvironmentVariable("AF_GITHUB_TOKEN");
var dryRun = args.Contains("--dry-run");
if (csvPath is null || repo is null || !GitHubContents.IsRepoName(repo) || string.IsNullOrWhiteSpace(token))
{
    Console.Error.WriteLine("usage: lastfm-import --csv <export.csv> --repo owner/name [--library <library.json>] [--dry-run]; token in AF_GITHUB_TOKEN");
    return 2;
}

var rows = LastFmImport.ParseCsv(File.ReadAllText(csvPath));
var cache = LibraryCache.Load(Arg("--library"));
var library = cache?.Tracks ?? [];
Console.WriteLine($"export: {rows.Count:N0} scrobbles, {DateTimeOffset.FromUnixTimeSeconds(rows.Min(r => r.Uts)):yyyy-MM-dd} to {DateTimeOffset.FromUnixTimeSeconds(rows.Max(r => r.Uts)):yyyy-MM-dd HH:mm} UTC");
Console.WriteLine($"library: {library.Count:N0} tracks{(cache is null ? " (none found: every length is the 4-minute fallback)" : "")}");

// A scratch copy of the repository's listens: what AudioFool recorded, and any earlier import.
var scratch = Path.Combine(Path.GetTempPath(), "lastfm-import-" + Guid.NewGuid().ToString("N")[..8]);
var log = ListenLog.Load(Path.Combine(scratch, "listens"), DateTime.UtcNow);
var sync = new ListenSync(log, new GitHubContents(repo, token), Path.Combine(scratch, "sync.json"));
await sync.SyncAsync(DateTimeOffset.UtcNow, CancellationToken.None);
var before = log.All();
Console.WriteLine($"repository: {before.Count(l => l.Device != LastFmImport.Device):N0} listens recorded by AudioFool, {before.Count(l => l.Device == LastFmImport.Device):N0} imported before");

var listens = LastFmImport.ToListens(rows, library, before);
var match = new ListeningMatch(library);
var known = listens.Count(l => match.Song(l.Artist, l.Title) is not null);
var already = listens.Count(l => before.Any(b => b.Key == l.Key));
Console.WriteLine($"import: {listens.Count:N0} listens ({rows.Count - listens.Count:N0} left out as AudioFool's own, {already:N0} already imported), "
    + $"{known:N0} with the library's length, {listens.Count - known:N0} with the average; {listens.Sum(l => l.HeardMs) / 60_000:N0} minutes");
foreach (var month in listens.GroupBy(ListenLog.FileNameFor).OrderBy(g => g.Key))
    Console.WriteLine($"  {month.Key}: {month.Count(),6:N0} plays, {month.Sum(l => l.HeardMs) / 60_000,7:N0} min");

if (dryRun)
{
    Console.WriteLine("dry run: nothing uploaded");
    return 0;
}

if (args.Contains("--replace"))
{
    // Writes each lastfm month file over the repository's as this import makes
    // it, rather than merged with it: for an import that was wrong (the first
    // one merged scrobbles sharing a second, 2026-12-02).
    var remote = new GitHubContents(repo, token);
    var shas = (await remote.ListAsync(ListenSync.RemoteFolder, CancellationToken.None)).ToDictionary(f => f.Name, f => f.Sha);
    foreach (var month in listens.GroupBy(ListenLog.FileNameFor).OrderBy(g => g.Key))
        await remote.PutAsync($"{ListenSync.RemoteFolder}/{month.Key}", ListenLog.Serialize(month), shas.GetValueOrDefault(month.Key),
            $"Listens: {month.Key} (Last.fm import, replaced)", CancellationToken.None);
    Console.WriteLine($"replaced {listens.GroupBy(ListenLog.FileNameFor).Count()} files");
    return 0;
}

foreach (var l in listens)
    log.Add(l);
var result = await sync.SyncAsync(DateTimeOffset.UtcNow, CancellationToken.None);
Console.WriteLine($"uploaded {result.Uploaded} files");
return 0;
