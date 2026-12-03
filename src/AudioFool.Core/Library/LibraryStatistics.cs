using AudioFool.Core.Models;

namespace AudioFool.Core.Library;

/// <summary>
/// Aggregate facts about a library, for the Statistics window. Pure arithmetic
/// over tracks the scan already holds: no file is opened, so it costs a few
/// milliseconds over 26,000 tracks and can be recomputed every time the window
/// opens rather than cached and invalidated.
/// </summary>
public sealed class LibraryStatistics
{
    public int TrackCount { get; init; }
    public int AlbumCount { get; init; }
    public int ArtistCount { get; init; }
    public TimeSpan TotalDuration { get; init; }
    public long TotalBytes { get; init; }

    /// <summary>One row per Kind-column value ("FLAC", "MP3", ...), most tracks first.</summary>
    public IReadOnlyList<Slice> FileTypes { get; init; } = [];

    /// <summary>Tracks by <see cref="QualityTier"/>, in tier order, empty tiers left out.</summary>
    public IReadOnlyList<Slice> Quality { get; init; } = [];

    /// <summary>Tracks by decade of their Year tag, oldest first, untagged last.</summary>
    public IReadOnlyList<Slice> Decades { get; init; } = [];

    /// <summary>Every checked field, the most often missing first.</summary>
    public IReadOnlyList<TagGap> TagGaps { get; init; } = [];

    /// <summary>
    /// Tracks carrying every essential tag: title, artist, album, year and track
    /// number. The disc fields are left out on purpose - a single-disc album
    /// rarely carries them and loses nothing by it - as are the album artist
    /// (the grouping falls back to the track artist) and the cover file.
    /// </summary>
    public int FullyTaggedCount { get; init; }

    /// <summary>
    /// Albums whose tracks disagree on a number that is the album's, in a fixed
    /// order: track total, disc total, then disc numbers that don't fit.
    /// </summary>
    public IReadOnlyList<AlbumGap> AlbumGaps { get; init; } = [];

    /// <summary>
    /// Tracks whose Album Artist isn't written as their Artist is, by how far
    /// apart the two are, in a fixed order: capitals only, spelling only, then a
    /// different name. A blank on either side is MISSING TAGS' business.
    /// </summary>
    public IReadOnlyList<ArtistGap> ArtistGaps { get; init; } = [];

    /// <summary>Tracks with a track or disc number, or either total, written with a leading zero.</summary>
    public LeadingZeroGap LeadingZeros { get; init; } = LeadingZeroGap.None;

    public static LibraryStatistics Empty { get; } = new();

    public const string UnknownDecade = "Unknown";

    /// <summary>
    /// Tracks by decade of their Year tag, oldest first, untagged last. On its own
    /// for Listening History, which shows it since 2026-12-03 (the user's call).
    /// </summary>
    public static IReadOnlyList<Slice> DecadesOf(IReadOnlyList<Track> tracks)
    {
        var total = tracks.Count;
        return [.. tracks
            .GroupBy(t => DecadeOf(t.Year))
            .OrderBy(g => g.Key ?? int.MaxValue)
            .Select(g => new Slice(
                g.Key is { } d ? $"{d}s" : UnknownDecade,
                g.Count(),
                Share(g.Count(), total),
                g.Sum(t => t.FileSize))
            {
                Filter = new TrackFilter(
                    g.Key is { } d2 ? $"From the {d2}s" : "Missing Year",
                    t => DecadeOf(t.Year) == g.Key),
            })];
    }

    public static LibraryStatistics Compute(MusicLibrary library)
    {
        var tracks = library.AllTracks;
        var total = tracks.Count;
        if (total == 0)
            return Empty;

        return new LibraryStatistics
        {
            TrackCount = total,
            AlbumCount = library.AlbumCount,
            ArtistCount = library.Artists.Count,
            TotalDuration = TimeSpan.FromTicks(tracks.Sum(t => t.Duration.Ticks)),
            TotalBytes = tracks.Sum(t => t.FileSize),

            // Every row carries the filter that reproduces it, built from the same
            // key its group was formed on, so clicking a row can never show a
            // different set of tracks from the one it counted.
            FileTypes = [.. tracks
                .GroupBy(KindOf, StringComparer.OrdinalIgnoreCase)
                .Select(g => new Slice(g.Key, g.Count(), Share(g.Count(), total), g.Sum(t => t.FileSize))
                {
                    Filter = new TrackFilter(g.Key,
                        t => string.Equals(KindOf(t), g.Key, StringComparison.OrdinalIgnoreCase)),
                })
                .OrderByDescending(s => s.Count)
                .ThenBy(s => s.Label, StringComparer.OrdinalIgnoreCase)],

            Quality = [.. tracks
                .GroupBy(Classify)
                .OrderBy(g => g.Key)
                .Select(g => new Slice(Describe(g.Key), g.Count(), Share(g.Count(), total), g.Sum(t => t.FileSize))
                {
                    Filter = new TrackFilter(Describe(g.Key), t => Classify(t) == g.Key),
                })],

            Decades = DecadesOf(tracks),

            TagGaps = [.. TagChecks
                .Select(c =>
                {
                    var missing = tracks.Count(c.IsMissing);
                    return new TagGap(c.Field, missing, Share(missing, total), c.Note)
                    {
                        Filter = new TrackFilter($"Missing {c.Field}", c.IsMissing),
                    };
                })
                .OrderByDescending(g => g.Missing)],

            FullyTaggedCount = tracks.Count(t => TagChecks.Where(c => c.Essential).All(c => !c.IsMissing(t))),

            // Judged on the sidebar's own albums, which is the grouping the
            // row's filter rebuilds, so the two always agree.
            AlbumGaps = [.. AlbumChecks
                .Select(c =>
                {
                    var failing = library.Artists.SelectMany(a => a.Albums).Where(c.Fails).ToList();
                    var failingTracks = failing.Sum(a => a.Tracks.Count);
                    return new AlbumGap(c.Label, failing.Count, failingTracks, Share(failingTracks, total), c.Note)
                    {
                        Filter = TrackFilter.ForAlbums(c.Label, c.Fails),
                    };
                })],

            // Tracks, not whole albums: the row shows just the tracks where the
            // two differ. Albums are the sidebar's, counted for the figure only.
            ArtistGaps = [.. ArtistChecks
                .Select(c =>
                {
                    bool Matches(Track t) => CompareArtists(t) == c.Mismatch;
                    var count = tracks.Count(Matches);
                    var albums = library.Artists.SelectMany(a => a.Albums).Count(a => a.Tracks.Any(Matches));
                    return new ArtistGap(c.Label, albums, count, Share(count, total), c.Note)
                    {
                        Filter = new TrackFilter(c.FilterName, Matches),
                    };
                })],

            LeadingZeros = CountLeadingZeros(library, total),
        };
    }

    /// <summary>
    /// The LEADING ZEROS row: tracks, not whole albums, so a fixed track leaves
    /// the filter; a track whose spelling isn't known yet is counted apart.
    /// </summary>
    private static LeadingZeroGap CountLeadingZeros(MusicLibrary library, int total)
    {
        static bool Padded(Track t) => t.LeadingZeros == true;
        var count = library.AllTracks.Count(Padded);
        return new LeadingZeroGap(
            library.Artists.SelectMany(a => a.Albums).Count(a => a.Tracks.Any(Padded)),
            count,
            Share(count, total),
            library.AllTracks.Count(t => t.LeadingZeros is null))
        {
            Filter = new TrackFilter("Leading zeros", Padded),
        };
    }

    /// <summary>The File types grouping key: the Kind column, or "Other" when blank.</summary>
    private static string KindOf(Track track) =>
        string.IsNullOrWhiteSpace(track.Kind) ? "Other" : track.Kind;

    // ------------------------------------------------------------ quality

    /// <summary>
    /// Classifies a track the way a listener would sort a collection when
    /// deciding what is worth upgrading. The order here is the display order.
    /// </summary>
    public static QualityTier Classify(Track track)
    {
        if (AudioFormats.IsDsd(track.FilePath))
            return QualityTier.Dsd;

        if (AudioFormats.IsModule(track.FilePath))
            return QualityTier.Module;

        // An .m4a is lossy by extension but may hold ALAC; TagReader has already
        // looked inside and said which, so Kind is the authority for it.
        var lossy = AudioFormats.IsLossy(track.FilePath)
                    && !string.Equals(track.Kind, "ALAC", StringComparison.OrdinalIgnoreCase);

        if (lossy)
            return track.Bitrate is >= HighBitrateKbps ? QualityTier.LossyHigh : QualityTier.LossyLow;

        return track.BitDepth is > 16 || track.SampleRate is > 48_000
            ? QualityTier.HiRes
            : QualityTier.CdQuality;
    }

    /// <summary>
    /// Where "good lossy" starts. 256 kbps is the iTunes Plus / Amazon rate;
    /// below it is where a lossless replacement is most audibly worth having.
    /// </summary>
    public const int HighBitrateKbps = 256;

    /// <summary>
    /// The Statistics row label, in the user's wording. "Over 256 kbps" includes
    /// 256 itself, as <see cref="Classify"/> does.
    /// </summary>
    public static string Describe(QualityTier tier) => tier switch
    {
        QualityTier.HiRes => "Hi-Res Lossless",
        QualityTier.CdQuality => "CD Quality Lossless",
        QualityTier.Dsd => "DSD",
        QualityTier.LossyHigh => $"Lossy - Over {HighBitrateKbps} kbps",
        QualityTier.LossyLow => $"Lossy - Under {HighBitrateKbps} kbps",
        QualityTier.Module => "Tracker Module",
        _ => tier.ToString(),
    };

    /// <summary>
    /// The now-playing bar's quality line: the tier without the bitrate split.
    /// </summary>
    public static string Badge(Track track) => Classify(track) switch
    {
        QualityTier.LossyHigh or QualityTier.LossyLow => "Lossy",
        var tier => Describe(tier),
    };

    // -------------------------------------------------------------- decades

    /// <summary>1994 → 1990. Null for untagged years.</summary>
    public static int? DecadeOf(int? year) => year is > 0 ? year.Value / 10 * 10 : null;

    // ----------------------------------------------------------------- tags

    private sealed record TagCheck(string Field, Func<Track, bool> IsMissing, bool Essential = false, string? Note = null);

    private const string DiscNote = "Mostly single-disc albums, where it rarely matters";

    /// <summary>
    /// The fields the tag editor can write, plus the cover file. Each test is
    /// the same emptiness the grid would show as a blank cell.
    /// </summary>
    private static readonly TagCheck[] TagChecks =
    [
        new("Title", t => string.IsNullOrWhiteSpace(t.Title), Essential: true),
        new("Artist", t => string.IsNullOrWhiteSpace(t.Artist), Essential: true),
        new("Album Artist", t => string.IsNullOrWhiteSpace(t.AlbumArtist)),
        new("Album", t => string.IsNullOrWhiteSpace(t.Album), Essential: true),
        new("Year", t => t.Year is not > 0, Essential: true),
        new("Track #", t => t.TrackNumber is not > 0, Essential: true),
        new("Track total", t => t.TrackCount is not > 0),
        new("Disc #", t => t.DiscNumber is not > 0, Note: DiscNote),
        new("Disc total", t => t.DiscCount is not > 0, Note: DiscNote),

        // Embedded pictures are read on demand for display and never cached, so
        // only the folder image is knowable here without opening every file.
        new("Cover image file", t => t.FolderArtPath is null,
            Note: "Folder images only - embedded artwork is not counted"),
    ];

    // ---------------------------------------------------- albums that disagree

    /// <summary>
    /// Album-wide numbers the tracks should agree on, which the album tag dialog
    /// shows as "Varies" when they don't. Disc # is not one: it rightly varies in
    /// every multi-disc set, so only a disc number that can't be right counts.
    /// </summary>
    private static readonly AlbumCheck[] AlbumChecks =
    [
        new("Track total varies", TrackTotalVaries,
            Note: "Within a disc - each disc of a set may have its own"),
        new("Disc total varies", DiscTotalVaries),
        new("Disc # doesn't fit", DiscNumberDoesNotFit,
            Note: "Missing on some tracks, or past the disc total"),
    ];

    /// <summary>
    /// Tracks on the same disc name different track totals, or some name one and
    /// some don't. A set whose discs each carry their own total is fine.
    /// </summary>
    public static bool TrackTotalVaries(Album album) => album.Tracks
        .GroupBy(t => t.DiscNumber)
        .Any(disc => disc.Select(t => t.TrackCount).Distinct().Skip(1).Any());

    /// <summary>The tracks name different disc totals, or some name one and some don't.</summary>
    public static bool DiscTotalVaries(Album album) =>
        album.Tracks.Select(t => t.DiscCount).Distinct().Skip(1).Any();

    /// <summary>
    /// Some tracks have a disc number and some don't, or a track's disc number is
    /// past its own disc total ("disc 2 of 1").
    /// </summary>
    public static bool DiscNumberDoesNotFit(Album album) =>
        (album.Tracks.Any(t => t.DiscNumber is > 0) && album.Tracks.Any(t => t.DiscNumber is not > 0))
        || album.Tracks.Any(t => t.DiscNumber is > 0 && t.DiscCount is > 0 && t.DiscNumber > t.DiscCount);

    private sealed record AlbumCheck(string Label, Func<Album, bool> Fails, string? Note = null);

    // ------------------------------------------------ artist vs album artist

    /// <summary>The rows, in display order. The filter name is what the chip and status line show.</summary>
    private static readonly ArtistCheck[] ArtistChecks =
    [
        new("Capitals differ", ArtistMismatch.Capitals, "Album Artist in different capitals"),
        new("Spelling differs", ArtistMismatch.Spelling, "Album Artist spelled differently",
            Note: "A leading \"The\", punctuation, accents, or \"&\" vs \"and\""),
        new("Different names", ArtistMismatch.DifferentName, "Different Album Artist"),
    ];

    private sealed record ArtistCheck(string Label, ArtistMismatch Mismatch, string FilterName, string? Note = null);

    /// <summary>
    /// How far a track's Album Artist is from its Artist. Spaces at either end
    /// don't count, and neither does a blank on either side (MISSING TAGS has
    /// those), so both of those read as <see cref="ArtistMismatch.None"/>.
    /// </summary>
    public static ArtistMismatch CompareArtists(Track track)
    {
        var artist = track.Artist?.Trim();
        var albumArtist = track.AlbumArtist?.Trim();

        if (string.IsNullOrEmpty(artist) || string.IsNullOrEmpty(albumArtist)
            || string.Equals(artist, albumArtist, StringComparison.Ordinal))
            return ArtistMismatch.None;

        if (string.Equals(artist, albumArtist, StringComparison.OrdinalIgnoreCase))
            return ArtistMismatch.Capitals;

        return SpellingKey(artist) == SpellingKey(albumArtist)
            ? ArtistMismatch.Spelling
            : ArtistMismatch.DifferentName;
    }

    /// <summary>
    /// A name with everything but its letters and digits taken out: no leading
    /// "The" (as the artist list sorts), "&amp;" read as "and", no accents, no
    /// capitals, no spaces or punctuation. "The Dirty Dozen Brass Band" and
    /// "Dirty Dozen Brass Band" give the same key; "Kx5" and "deadmau5" don't.
    /// </summary>
    private static string SpellingKey(string name)
    {
        var plain = SortRules.ArtistSortKey(name)
            .Replace("&", " and ")
            .Normalize(System.Text.NormalizationForm.FormD);

        var key = new System.Text.StringBuilder(plain.Length);
        foreach (var c in plain)
        {
            if (char.IsLetterOrDigit(c))
                key.Append(char.ToLowerInvariant(c));
        }
        return key.ToString();
    }

    private static double Share(int count, int total) => total == 0 ? 0 : (double)count / total;
}

/// <summary>Display order matters: the Quality list is sorted by this.</summary>
public enum QualityTier
{
    HiRes,
    CdQuality,
    LossyHigh,
    LossyLow,
    Module,
    Dsd,   // last, the user's call
}

/// <param name="Share">Fraction of all tracks, 0 to 1.</param>
public sealed record Slice(string Label, int Count, double Share, long Bytes)
{
    /// <summary>Selects exactly the <see cref="Count"/> tracks this row counted.</summary>
    public TrackFilter? Filter { get; init; }
}

/// <param name="Share">Fraction of all tracks missing this field, 0 to 1.</param>
public sealed record TagGap(string Field, int Missing, double Share, string? Note)
{
    /// <summary>Selects exactly the <see cref="Missing"/> tracks without this field.</summary>
    public TrackFilter? Filter { get; init; }
}

/// <param name="Albums">Albums that fail the check.</param>
/// <param name="Tracks">Every track of those albums: what clicking the row shows.</param>
/// <param name="Share">Fraction of all tracks in those albums, 0 to 1.</param>
public sealed record AlbumGap(string Check, int Albums, int Tracks, double Share, string? Note)
{
    /// <summary>Selects exactly the <see cref="Tracks"/> of the failing albums.</summary>
    public TrackFilter? Filter { get; init; }
}

/// <summary>How a track's Album Artist differs from its Artist; see <see cref="LibraryStatistics.CompareArtists"/>.</summary>
public enum ArtistMismatch
{
    None,
    Capitals,
    Spelling,
    DifferentName,
}

/// <param name="Albums">The sidebar's albums holding at least one of the tracks.</param>
/// <param name="Tracks">The tracks whose two artists differ this way: what clicking the row shows.</param>
/// <param name="Share">Fraction of all tracks, 0 to 1.</param>
public sealed record ArtistGap(string Check, int Albums, int Tracks, double Share, string? Note)
{
    /// <summary>Selects exactly the <see cref="Tracks"/> this row counted.</summary>
    public TrackFilter? Filter { get; init; }
}

/// <param name="Albums">The sidebar's albums holding at least one of the tracks.</param>
/// <param name="Tracks">Tracks with a number written like "01": what clicking the row shows.</param>
/// <param name="Share">Fraction of all tracks, 0 to 1.</param>
/// <param name="Unknown">Tracks whose numbers' spelling isn't known yet (<see cref="Track.LeadingZeros"/> null), left out of the count.</param>
public sealed record LeadingZeroGap(int Albums, int Tracks, double Share, int Unknown)
{
    public static LeadingZeroGap None { get; } = new(0, 0, 0, 0);

    /// <summary>Selects exactly the <see cref="Tracks"/> this row counted.</summary>
    public TrackFilter? Filter { get; init; }
}

/// <summary>
/// A named subset of the library - "Missing Year", "FLAC", "From the 1990s" -
/// that the browser can be narrowed to. The name is what the filter chip and the
/// status bar show while it is on. Applied to the current tracks each time the
/// view is rebuilt, so a fixed track (or album) leaves it.
/// </summary>
public sealed class TrackFilter
{
    private readonly Func<IReadOnlyList<Track>, IReadOnlyList<Track>> _apply;

    /// <summary>A filter that judges each track on its own.</summary>
    public TrackFilter(string description, Func<Track, bool> matches)
        : this(description, tracks => tracks.Where(matches).ToList())
    {
    }

    private TrackFilter(string description, Func<IReadOnlyList<Track>, IReadOnlyList<Track>> apply)
    {
        Description = description;
        _apply = apply;
    }

    /// <summary>
    /// A filter that judges albums, and keeps every track of an album that
    /// matches. The albums are grouped as the sidebar groups them.
    /// </summary>
    public static TrackFilter ForAlbums(string description, Func<Album, bool> matches) =>
        new(description, tracks => LibraryScanner.Build(tracks).Artists
            .SelectMany(a => a.Albums)
            .Where(matches)
            .SelectMany(a => a.Tracks)
            .ToList());

    public string Description { get; }

    /// <summary>
    /// The Quality Check row this filter shows, so its songs can be cleared from
    /// it; null for every other filter.
    /// </summary>
    public Analysis.QualityFlag? QualityFlag { get; init; }

    /// <summary>The "Cleared by you" row: songs that can be put back.</summary>
    public bool ShowsQualityClearances { get; init; }

    /// <summary>The cover check's "Extra covers" row: albums whose best cover can be kept.</summary>
    public bool ShowsExtraCovers { get; init; }

    /// <summary>One of the PNG COVERS rows: what Convert PNG Covers to JPEG acts on; null for every other filter.</summary>
    public Art.PngCoverKind? PngCovers { get; init; }

    /// <summary>
    /// The "PNG cover files" row's folders. A converted folder is taken out, so it
    /// leaves the filter without looking in every folder again.
    /// </summary>
    public Art.PngFolderSet? PngFolders { get; init; }

    public IReadOnlyList<Track> Apply(IReadOnlyList<Track> tracks) => _apply(tracks);

    public override string ToString() => Description;
}
