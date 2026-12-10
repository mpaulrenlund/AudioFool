using System.Text;
using TagLib.Id3v2;
using Id3Tag = TagLib.Id3v2.Tag;

namespace AudioFool.Core.Lyrics;

/// <summary>
/// A song's own .lrc file: beside it, with the same name ("03 Song.flac" →
/// "03 Song.lrc"), as LRCGET, foobar2000 and most players keep them. Read only;
/// nothing here writes one. Windows' names ignore case, so "03 Song.LRC" is found too.
/// </summary>
public static class LrcFile
{
    /// <summary>Larger than any lyrics; anything bigger isn't one.</summary>
    public const long MaxBytes = 1_000_000;

    private static readonly Encoding Western = CreateWestern();

    /// <summary>Where the song's .lrc file would be: the song's path with its extension swapped.</summary>
    public static string PathFor(string songPath) => Path.ChangeExtension(songPath, ".lrc");

    /// <summary>The text of the song's .lrc file, or null when it has none (or it can't be read: the drive away).</summary>
    public static string? Read(string songPath)
    {
        try
        {
            var file = new FileInfo(PathFor(songPath));
            if (!file.Exists || file.Length > MaxBytes)
                return null;
            return Decode(System.IO.File.ReadAllBytes(file.FullName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// The file's text: UTF-8 (with or without its mark), UTF-16 with its mark, and
    /// otherwise Windows' Western code page, which older Windows tools wrote.
    /// </summary>
    public static string Decode(byte[] bytes)
    {
        if (bytes is [0xEF, 0xBB, 0xBF, ..])
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes is [0xFF, 0xFE, ..])
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes is [0xFE, 0xFF, ..])
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Western.GetString(bytes);
        }
    }

    private static Encoding CreateWestern()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1252);
    }
}

/// <summary>
/// The lyrics a song's own files hold: its .lrc file, then its tags, timed over
/// plain (the user's call on the phone, 2026-11-11, kept here). Reads the disk,
/// so off the UI thread.
/// </summary>
public static class LocalLyrics
{
    /// <summary>The song's own lyrics, or null when it has none (or its folder can't be reached).</summary>
    public static SongLyrics? Read(string songPath)
    {
        List<(string, LyricsSource)> texts = [];
        if (LrcFile.Read(songPath) is { } lrc)
        {
            // A timed .lrc file is the answer: the tags needn't be read.
            if (Lrc.Parse(lrc, LyricsSource.LrcFile) is { Synced: true } timed)
                return timed;
            texts.Add((lrc, LyricsSource.LrcFile));
        }

        foreach (var text in TagTexts(songPath))
            texts.Add((text, LyricsSource.Tags));
        return Lrc.Pick(texts);
    }

    /// <summary>
    /// The lyrics in the file's tags, timed ones first: an ID3v2 SYLT frame timed in
    /// milliseconds, written out as LRC lines ("[01:02.345]text"); then every USLT
    /// frame (any description), the tag's LYRICS (Vorbis, MP4, APE, ASF), and
    /// SYNCEDLYRICS and UNSYNCEDLYRICS, as they are (often LRC too). The phone reads
    /// the same through TagLib's C++. Empty when there are none or the file can't be read.
    /// </summary>
    public static IReadOnlyList<string> TagTexts(string songPath)
    {
        List<string> texts = [];
        TagLib.File? file;
        try
        {
            file = TagLib.File.Create(songPath, TagLib.ReadStyle.Average | TagLib.ReadStyle.PictureLazy);
        }
        catch (Exception ex) when (ex is TagLib.UnsupportedFormatException or TagLib.CorruptFileException
                                     or NotSupportedException or IOException or UnauthorizedAccessException
                                     or ArgumentException)
        {
            return texts;
        }

        using (file)
        {
            void Add(string? text)
            {
                if (!string.IsNullOrWhiteSpace(text) && !texts.Contains(text))
                    texts.Add(text);
            }

            if (file.GetTag(TagLib.TagTypes.Id3v2, false) is Id3Tag id3)
            {
                foreach (var sylt in id3.GetFrames<SynchronisedLyricsFrame>())
                {
                    if (sylt.Format != TimestampFormat.AbsoluteMilliseconds
                        || sylt.Type is not (SynchedTextType.Lyrics or SynchedTextType.Other))
                        continue;
                    var lrc = SyltAsLrc(sylt.Text.Select(t => (TimeMs: t.Time, Text: (string?)t.Text)));
                    if (lrc.Length > 0)
                    {
                        Add(lrc);
                        break;
                    }
                }
                foreach (var uslt in id3.GetFrames<UnsynchronisedLyricsFrame>())
                    Add(uslt.Text);
                foreach (var name in (string[])["SYNCEDLYRICS", "UNSYNCEDLYRICS", "LYRICS"])
                    if (UserTextInformationFrame.Get(id3, name, false) is { } txxx)
                        Add(string.Join("\n", txxx.Text));
            }

            Add(file.Tag.Lyrics);

            if (file.GetTag(TagLib.TagTypes.Xiph, false) is TagLib.Ogg.XiphComment xiph)
                foreach (var name in (string[])["SYNCEDLYRICS", "UNSYNCEDLYRICS"])
                    foreach (var value in xiph.GetField(name))
                        Add(value);

            if (file.GetTag(TagLib.TagTypes.Ape, false) is TagLib.Ape.Tag ape)
                foreach (var name in (string[])["SYNCEDLYRICS", "UNSYNCEDLYRICS"])
                    Add(ape.GetItem(name)?.ToString());

            if (file.GetTag(TagLib.TagTypes.Apple, false) is TagLib.Mpeg4.AppleTag apple)
                foreach (var name in (string[])["SYNCEDLYRICS", "UNSYNCEDLYRICS"])
                    Add(apple.GetDashBox("com.apple.iTunes", name));
        }
        return texts;
    }

    /// <summary>A SYLT frame's timed text as LRC lines, one per entry, line breaks inside an entry made spaces.</summary>
    public static string SyltAsLrc(IEnumerable<(long TimeMs, string? Text)> entries)
    {
        var lrc = new StringBuilder();
        foreach (var (ms, text) in entries)
        {
            var words = (text ?? "").Trim().Replace('\n', ' ').Replace('\r', ' ');
            lrc.Append($"[{ms / 60000:00}:{ms / 1000 % 60:00}.{ms % 1000:000}]{words}\n");
        }
        return lrc.ToString();
    }
}
