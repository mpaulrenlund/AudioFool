using System.Text.Json;
using AudioFool.Core.Library;

namespace AudioFool.Core.History;

/// <summary>What one sync did.</summary>
public sealed record SyncResult(int Downloaded, int Uploaded, DateTimeOffset At);

/// <summary>
/// Keeps the local month files and the repository's <c>listens/</c> folder the
/// same, so the desktop and the phone each see the other's listens.
/// <para>
/// Each file is compared by sha, so a sync with nothing new is one request. A
/// file changed on GitHub is downloaded and merged in (<see cref="ListenLog.Merge"/>);
/// a file with listens GitHub lacks is uploaded, merged, over the version just
/// read. Merging only ever adds, so whichever device syncs first, nothing is
/// lost; if both write one file at once GitHub refuses the second write, and
/// the next sync reads and merges again.
/// </para>
/// <para>
/// The state file remembers, per file, the sha last seen on GitHub and the sha
/// of the local listens at that moment: a file whose local listens changed since
/// is uploaded even when GitHub's copy didn't change.
/// </para>
/// </summary>
public sealed class ListenSync(ListenLog log, GitHubContents remote, string statePath)
{
    public const string RemoteFolder = "listens";

    public static string DefaultStatePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AudioFool",
        "listens-sync.json");

    private static readonly JsonSerializerOptions StateOptions = new() { WriteIndented = true };

    private readonly SemaphoreSlim _running = new(1, 1);

    /// <summary>One sync at a time; a call while one runs waits for it. Throws <see cref="GitHubException"/>.</summary>
    public async Task<SyncResult> SyncAsync(DateTimeOffset now, CancellationToken ct)
    {
        await _running.WaitAsync(ct);
        try
        {
            var state = LoadState(now);
            var remoteFiles = (await remote.ListAsync(RemoteFolder, ct))
                .Where(f => ListenLog.IsFileName(f.Name))
                .ToDictionary(f => f.Name, f => f.Sha, StringComparer.Ordinal);

            int downloaded = 0, uploaded = 0;
            var names = remoteFiles.Keys.Union(log.FileNames(), StringComparer.Ordinal).Order(StringComparer.Ordinal);

            foreach (var name in names)
            {
                ct.ThrowIfCancellationRequested();
                var remoteSha = remoteFiles.GetValueOrDefault(name);
                var known = state.Files.GetValueOrDefault(name);
                var needsUpload = remoteSha is null;

                if (remoteSha is not null && remoteSha != known?.Remote)
                {
                    var bytes = await remote.GetAsync($"{RemoteFolder}/{name}", ct);
                    downloaded++;

                    IReadOnlyList<Listen> theirs;
                    try
                    {
                        theirs = ListenLog.Parse(bytes);
                    }
                    catch (JsonException)
                    {
                        // Not ours to fix by hand: leave it, and don't write over it.
                        continue;
                    }

                    needsUpload = log.Merge(name, theirs).OtherLacks;
                }
                else if (remoteSha is not null)
                {
                    needsUpload = known!.Local != LocalSha(name);
                }

                if (needsUpload && log.FileNames().Contains(name))
                {
                    var bytes = log.Serialize(name);
                    remoteSha = await remote.PutAsync($"{RemoteFolder}/{name}", bytes, remoteSha, $"Listens: {name}", ct);
                    uploaded++;
                }

                state.Files[name] = new FileState(remoteSha, LocalSha(name));
            }

            log.Save();
            SaveState(state);
            return new SyncResult(downloaded, uploaded, now);
        }
        finally
        {
            _running.Release();
        }
    }

    private string LocalSha(string name) => GitHubContents.BlobSha(log.Serialize(name));

    private SyncState LoadState(DateTimeOffset now)
    {
        var (state, _) = SafeJsonFile.Load<SyncState>(statePath, now.UtcDateTime, StateOptions);
        return state ?? new SyncState();
    }

    private void SaveState(SyncState state) =>
        SafeJsonFile.Write(statePath, JsonSerializer.SerializeToUtf8Bytes(state, StateOptions));

    internal sealed class SyncState
    {
        public Dictionary<string, FileState> Files { get; set; } = new(StringComparer.Ordinal);
    }

    internal sealed record FileState(string? Remote, string Local);
}
