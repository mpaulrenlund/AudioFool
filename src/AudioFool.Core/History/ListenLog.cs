using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AudioFool.Core.Library;

namespace AudioFool.Core.History;

/// <summary>
/// Every listen this device knows of, its own and the other device's, kept as
/// one JSON file per device and month: <c>desktop-2026-12.json</c>,
/// <c>phone-2026-12.json</c>. A device only ever adds to its own files; the
/// other device's arrive through <see cref="ListenSync"/>. The same names are
/// used in the GitHub repository, so a file is the unit of sync.
/// <para>
/// Two copies of one file are put together by <see cref="Merge"/>: every listen
/// in either, and for a listen in both (same device and start), the one heard
/// longer. So no copy ever loses a listen, and merging in any order gives the
/// same result.
/// </para>
/// <para>Thread-safe: playback adds on the UI thread while a sync runs in the background.</para>
/// </summary>
public sealed partial class ListenLog
{
    public const int FormatVersion = 1;

    public static string DefaultFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AudioFool",
        "listens");

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly object _gate = new();
    private readonly object _saveGate = new();
    private readonly string _folder;
    private readonly Dictionary<string, Dictionary<string, Listen>> _files = new(StringComparer.Ordinal);
    private readonly HashSet<string> _unsaved = new(StringComparer.Ordinal);

    private ListenLog(string folder) => _folder = folder;

    public string Folder => _folder;

    /// <summary>Raised, on whichever thread made the change, when listens were added or changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Reads every month file in <paramref name="folder"/>. Never throws; a damaged file is moved aside by <see cref="SafeJsonFile"/>.</summary>
    public static ListenLog Load(string folder, DateTime nowUtc)
    {
        var log = new ListenLog(folder);
        if (!Directory.Exists(folder))
            return log;

        // A list first: a damaged file is moved aside while reading.
        foreach (var path in Directory.GetFiles(folder, "*.json"))
        {
            var name = Path.GetFileName(path);
            if (!IsFileName(name))
                continue;

            var (saved, _) = SafeJsonFile.Load<ListenFile>(path, nowUtc, JsonOptions);
            if (saved?.Listens is { } listens)
                log.MergeInto(name, listens);
        }

        // What was just read is what is on disk.
        log._unsaved.Clear();
        return log;
    }

    /// <summary>The month file a listen belongs in: its device and its UTC month.</summary>
    public static string FileNameFor(Listen listen) =>
        $"{listen.Device}-{listen.StartedAt.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture)}.json";

    /// <summary>A name this log would write: device, year and month. Anything else in the folder or the repository is left alone.</summary>
    public static bool IsFileName(string name) => FileNamePattern().IsMatch(name);

    [GeneratedRegex(@"^[a-z0-9_]+-\d{4}-\d{2}\.json$", RegexOptions.CultureInvariant)]
    private static partial Regex FileNamePattern();

    public IReadOnlyList<Listen> All()
    {
        lock (_gate)
            return [.. _files.Values.SelectMany(f => f.Values)];
    }

    public IReadOnlyList<string> FileNames()
    {
        lock (_gate)
            return [.. _files.Keys];
    }

    /// <summary>
    /// Adds a listen, or updates one already there (a listen in progress is
    /// saved as it goes). A shorter copy never replaces a longer one.
    /// </summary>
    public void Add(Listen listen)
    {
        bool changed;
        lock (_gate)
            changed = MergeInto(FileNameFor(listen), [listen]);

        if (changed)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Puts another copy of a file (from the repository) together with this one.
    /// Returns whether this log gained anything, and whether the other copy
    /// lacks anything this log has (so it needs uploading).
    /// </summary>
    public (bool Gained, bool OtherLacks) Merge(string fileName, IReadOnlyList<Listen> other)
    {
        bool gained;
        bool otherLacks;
        lock (_gate)
        {
            gained = MergeInto(fileName, other);
            var theirs = other.GroupBy(l => l.Key).ToDictionary(g => g.Key, g => g.Max(l => l.HeardMs));
            otherLacks = _files.TryGetValue(fileName, out var mine)
                && mine.Values.Any(l => !theirs.TryGetValue(l.Key, out var heard) || heard < l.HeardMs);
        }

        if (gained)
            Changed?.Invoke(this, EventArgs.Empty);
        return (gained, otherLacks);
    }

    /// <summary>One file's listens as JSON: oldest first, so the same listens always give the same bytes.</summary>
    public byte[] Serialize(string fileName)
    {
        lock (_gate)
            return Serialize(_files.TryGetValue(fileName, out var file) ? file.Values : []);
    }

    public static byte[] Serialize(IEnumerable<Listen> listens) =>
        JsonSerializer.SerializeToUtf8Bytes(
            new ListenFile
            {
                Version = FormatVersion,
                Listens = [.. listens.OrderBy(l => l.At).ThenBy(l => l.Device, StringComparer.Ordinal)],
            },
            JsonOptions);

    /// <summary>A file's listens; throws <see cref="JsonException"/> when it isn't one.</summary>
    public static IReadOnlyList<Listen> Parse(byte[] json) =>
        JsonSerializer.Deserialize<ListenFile>(json, JsonOptions)?.Listens
        ?? throw new JsonException("Not a listens file.");

    /// <summary>
    /// Writes every file changed since the last save. Throws as file calls do;
    /// a file that failed stays unsaved for the next call.
    /// </summary>
    public void Save()
    {
        // The bytes are made under the log's lock and written outside it, so
        // playback adding a listen never waits on the disk.
        lock (_saveGate)
        {
            List<(string Name, byte[] Bytes)> pending;
            lock (_gate)
            {
                pending = [.. _unsaved.Select(n => (n, Serialize(_files[n].Values)))];
                _unsaved.Clear();
            }

            for (var i = 0; i < pending.Count; i++)
            {
                try
                {
                    SafeJsonFile.Write(Path.Combine(_folder, pending[i].Name), pending[i].Bytes);
                }
                catch
                {
                    lock (_gate)
                        foreach (var (name, _) in pending.Skip(i))
                            _unsaved.Add(name);
                    throw;
                }
            }
        }
    }

    public bool HasUnsaved
    {
        get
        {
            lock (_gate)
                return _unsaved.Count > 0;
        }
    }

    private bool MergeInto(string fileName, IEnumerable<Listen> listens)
    {
        if (!_files.TryGetValue(fileName, out var file))
            _files[fileName] = file = new Dictionary<string, Listen>(StringComparer.Ordinal);

        var changed = false;
        foreach (var listen in listens)
        {
            if (listen.At <= 0 || listen.HeardMs < 0 || listen.Device.Length == 0)
                continue;

            if (file.TryGetValue(listen.Key, out var have) && have.HeardMs >= listen.HeardMs)
                continue;

            file[listen.Key] = listen;
            changed = true;
        }

        if (changed)
            _unsaved.Add(fileName);
        return changed;
    }

    internal sealed class ListenFile
    {
        public int Version { get; set; }
        public List<Listen>? Listens { get; set; }
    }
}
