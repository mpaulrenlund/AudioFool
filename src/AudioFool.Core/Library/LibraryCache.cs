using System.Text.Json;
using System.Text.Json.Serialization;
using AudioFool.Core.Models;
using AudioFool.Core.Playback;

namespace AudioFool.Core.Library;

/// <summary>
/// The scanned library, persisted so startup doesn't have to re-read every tag.
/// <para>
/// Reading tags from 26,000 files takes about 18 seconds; loading them back from
/// this file takes about a third of a second. Nothing else about a scan is
/// expensive - enumerating the files is under 0.2s and grouping them is 0.04s -
/// so the tags are the only thing worth storing.
/// </para>
/// <para>
/// Lives under LocalApplicationData rather than beside the settings in Roaming:
/// it's a rebuildable cache, and there's no sense syncing 14 MB of it between
/// machines whose file paths won't even match.
/// </para>
/// </summary>
public sealed class LibraryCache
{
    /// <summary>
    /// Bump when <see cref="Track"/> changes shape in a way that makes old files
    /// unreadable or wrong. A mismatch is treated as "no cache", not an error.
    /// <para>
    /// Version 2 added <see cref="Track.TrackCount"/> and <see cref="Track.DiscCount"/>.
    /// Adding a field would normally deserialise as null and need no bump, but
    /// null is exactly the problem here: every cached track still matches its
    /// file on size and write time, so the incremental scan would never re-read a
    /// tag and the two new columns would stay blank for good. Discarding the
    /// cache costs one ~18 s full scan and is the only thing that fills them.
    /// </para>
    /// <para>
    /// Version 3 added <see cref="Track.ReleaseDate"/>, with the same problem. But
    /// a version 2 cache is still loaded and shown, because it is right about
    /// everything else. <see cref="NeedsReread"/> tells the scan to re-read every
    /// file's tags in the background (about a minute off the USB drive), so the
    /// window never sits empty the way a discarded cache would leave it.
    /// </para>
    /// <para>
    /// Version 4 added <see cref="Track.LeadingZeros"/> (session 76), read again
    /// the same way. A track the re-read can't reach (its drive unplugged) keeps
    /// null, and the scan reads it once it can (<see cref="LibraryScanner"/>).
    /// </para>
    /// </summary>
    public const int CurrentVersion = 4;

    /// <summary>The oldest version still worth showing while <see cref="NeedsReread"/> refreshes it.</summary>
    public const int OldestShownVersion = 2;

    public int Version { get; set; } = CurrentVersion;

    /// <summary>
    /// True for an older cache: its tracks are shown, but every tag is re-read
    /// in the next scan because an older cache lacks fields this version needs.
    /// </summary>
    [JsonIgnore]
    public bool NeedsReread => Version < CurrentVersion;

    /// <summary>Folders this cache was built from, to spot a changed library root.</summary>
    public List<string> Folders { get; set; } = [];

    public DateTime SavedUtc { get; set; }

    public List<Track> Tracks { get; set; } = [];

    [JsonIgnore]
    public static string CacheDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AudioFool");

    [JsonIgnore]
    public static string CachePath { get; } = Path.Combine(CacheDirectory, "library.json");

    // Indented output would add several megabytes for no benefit; nobody reads this
    // by hand, and the writer is on the UI's critical path at shutdown.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Loads the cache, or null when there isn't a usable one. Never throws: a
    /// corrupt or half-written cache should cost a slow startup, not a crash.
    /// A missing or damaged one is read from the save before (session 71,
    /// <see cref="SafeJsonFile"/>): with the music drive unplugged, no cache would
    /// mean no library until it is back.
    /// </summary>
    public static LibraryCache? Load(string? path = null)
    {
        var (cache, _) = SafeJsonFile.Load<LibraryCache>(path ?? CachePath, DateTime.UtcNow, JsonOptions);

        if (cache is null
            || cache.Version is < OldestShownVersion or > CurrentVersion
            || cache.Tracks.Count == 0)
            return null;

        return cache;
    }

    /// <summary>
    /// <paramref name="version"/> is lower than current only when a re-read could
    /// not reach every folder: tracks carried over from an unplugged drive still
    /// lack the new fields, so the next start must re-read again.
    /// </summary>
    public static LibraryCache From(IEnumerable<string> folders, IEnumerable<Track> tracks, int version = CurrentVersion) =>
        new()
        {
            Version = version,
            Folders = [.. folders],
            SavedUtc = DateTime.UtcNow,
            Tracks = [.. tracks],
        };

    /// <summary>
    /// Written beside the old one, flushed to the disk and swapped in, the old one
    /// kept as <c>library.json.bak</c> (<see cref="SafeJsonFile"/>, session 71), so a
    /// crash or power cut mid-save leaves a good cache, and a damaged one has a copy.
    /// </summary>
    public void Save(string? path = null)
    {
        try
        {
            SafeJsonFile.Write(path ?? CachePath, stream => JsonSerializer.Serialize(stream, this, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException
                                     or UnauthorizedAccessException
                                     or NotSupportedException)
        {
            // A cache that fails to save just means the next start is slow.
            PlaybackDiagnostics.Note($"library cache not saved: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public static void Delete()
    {
        try
        {
            // The backup too, or the next load would bring it back.
            foreach (var file in new[] { CachePath, SafeJsonFile.BackupPathFor(CachePath) })
            {
                if (File.Exists(file))
                    File.Delete(file);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing useful to do about it.
        }
    }

    /// <summary>
    /// Whether the cache was built from the same set of folders, ignoring order and
    /// case. When it wasn't, the cached tracks are still useful as a tag source but
    /// shouldn't be shown as-is - they may cover folders that are no longer watched.
    /// </summary>
    public bool CoversSameFolders(IEnumerable<string> folders) =>
        Folders.ToHashSet(StringComparer.OrdinalIgnoreCase)
               .SetEquals(folders.ToHashSet(StringComparer.OrdinalIgnoreCase));

    /// <summary>Cached tracks keyed by path, for the incremental scan to look up.</summary>
    public Dictionary<string, Track> ByPath()
    {
        var map = new Dictionary<string, Track>(Tracks.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var track in Tracks)
            map[track.FilePath] = track;

        return map;
    }
}
