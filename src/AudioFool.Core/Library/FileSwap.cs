namespace AudioFool.Core.Library;

/// <summary>
/// Puts a rewritten copy of a song in the original's place, beside which it was
/// made. <see cref="File.Replace(string, string, string?)"/> does it in one step
/// on the drive and keeps the original's creation date (Recently Added sorts by
/// it), its attributes and its permissions.
/// <para>
/// The original is kept under a backup name until the copy is in place. Without
/// one, Windows can fail partway (ERROR_UNABLE_TO_MOVE_REPLACEMENT_2, the drive
/// going, say) with the original gone and only the copy left, which the caller
/// then deletes as a failed working copy. With one, a swap that breaks off is put
/// back; if even that can't be done, the backup is left, named after the song,
/// for <see cref="LibraryScanner"/> to report.
/// </para>
/// </summary>
public static class FileSwap
{
    /// <summary>Every working file AudioFool leaves beside a song starts with this; a scan ignores them as songs.</summary>
    public const string Prefix = ".audiofool-";

    /// <summary>A song's own bytes, kept while it is swapped: never deleted automatically.</summary>
    public const string BackupPrefix = Prefix + "backup-";

    /// <summary>A working copy is named this, a GUID and ".part"; one left by a crash is safe to delete.</summary>
    public const string WorkingSuffix = ".part";

    /// <summary>
    /// Replaces <paramref name="original"/> with <paramref name="copy"/>. Throws
    /// what <see cref="File.Replace(string, string, string?)"/> throws, with the
    /// original back in its place whenever that can be done.
    /// </summary>
    public static void Replace(string copy, string original)
    {
        // The copy onto the disk before it takes the song's place: with the drive
        // pulled or the power cut just after, the song is the old one or the new
        // one, never a copy the disk hadn't finished writing. For every caller,
        // whoever wrote the copy (TagLib, TagPadding, a FileStream).
        using (var written = new FileStream(copy, FileMode.Open, FileAccess.Write, FileShare.None))
            written.Flush(flushToDisk: true);

        var backup = Path.Combine(Path.GetDirectoryName(original)!,
            $"{BackupPrefix}{Guid.NewGuid():N}-{Path.GetFileName(original)}.bak");

        try
        {
            File.Replace(copy, original, backup);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Broke off with the original moved to the backup name: put it back.
            if (!File.Exists(original) && File.Exists(backup))
            {
                try { File.Move(backup, original); }
                catch (Exception moveEx) when (moveEx is IOException or UnauthorizedAccessException) { }
            }

            throw;
        }

        try { File.Delete(backup); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// Writes <paramref name="bytes"/> as <paramref name="path"/>, replacing any file
    /// there, without ever leaving it half-written: they go to a working file beside
    /// it, onto the disk, and that is renamed over it. Stopped partway, the old file
    /// is whole (and the working file a leftover the scan deletes). For small files
    /// such as a folder's cover; a song is swapped with <see cref="Replace"/>.
    /// </summary>
    public static void WriteWhole(string path, byte[] bytes)
    {
        var working = Path.Combine(Path.GetDirectoryName(path)!, $"{Prefix}write-{Guid.NewGuid():N}{WorkingSuffix}");
        try
        {
            WriteNew(working, bytes);
            File.Move(working, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(working); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Writes <paramref name="bytes"/> as a new file <paramref name="path"/>, on the disk before it returns.</summary>
    public static void WriteNew(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    /// <summary>
    /// How long a working copy goes unwritten before it is taken for one a crash
    /// left: a save can be under way during a scan, and its copy is written to
    /// throughout.
    /// </summary>
    public static readonly TimeSpan LeftoverAge = TimeSpan.FromMinutes(10);

    /// <summary>A working copy a save may have left beside a song: safe to delete once it is old enough.</summary>
    public static bool IsWorkingCopy(string path)
    {
        var name = Path.GetFileName(path);
        return name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
               && !name.StartsWith(BackupPrefix, StringComparison.OrdinalIgnoreCase)
               && name.EndsWith(WorkingSuffix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A song's own bytes, left by a swap that broke off and couldn't be put back.</summary>
    public static bool IsBackup(string path) =>
        Path.GetFileName(path).StartsWith(BackupPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Deletes the working copies not written for <see cref="LeftoverAge"/>; the
    /// number deleted. Never touches a backup.
    /// </summary>
    public static int DeleteLeftovers(IEnumerable<string> paths, DateTime nowUtc)
    {
        var deleted = 0;
        foreach (var path in paths.Where(IsWorkingCopy))
        {
            try
            {
                if (nowUtc - File.GetLastWriteTimeUtc(path) < LeftoverAge)
                    continue;

                File.Delete(path);
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return deleted;
    }
}
