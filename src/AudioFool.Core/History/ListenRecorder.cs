using AudioFool.Core.Models;

namespace AudioFool.Core.History;

/// <summary>
/// Records playback into the <see cref="ListenLog"/>: feeds <see cref="ListenTracker"/>,
/// adds each listen when it ends, and saves a listen in progress after every
/// <see cref="CheckpointMs"/> heard, so closing the app or a crash loses at most
/// that much. Saves run in the background and never throw back into playback;
/// a failed save is retried by the next one.
/// <para>Called from one thread (the UI's).</para>
/// </summary>
public sealed class ListenRecorder(ListenLog log, string device, TimeProvider? clock = null)
{
    public const long CheckpointMs = 30_000;

    private readonly ListenTracker _tracker = new(device);
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private long _checkpointedMs;
    private Task _saving = Task.CompletedTask;

    /// <summary>Raised when a listen ended as a play: a moment to sync.</summary>
    public event EventHandler<Listen>? PlayRecorded;

    public void TrackStarted(Track track, TimeSpan length) =>
        Record(_tracker.Start(track, length, _clock.GetUtcNow()));

    public void Stopped() => Record(_tracker.Stop());

    public void TrackRetagged(Track track) => _tracker.Retag(track);

    /// <summary>
    /// The heard position, with the track the engine says is playing. A gapless
    /// hand-over posts the track change a tick or two after the audio moved on;
    /// those ticks are skipped rather than read as the old song jumping back.
    /// </summary>
    public void Advance(TimeSpan position, Track? playing = null)
    {
        if (playing is not null && _tracker.Current is { } current
            && !string.Equals(playing.FilePath, current.FilePath, StringComparison.OrdinalIgnoreCase))
            return;

        Record(_tracker.Advance(position, _clock.GetUtcNow()));

        if (_tracker.HeardMs - _checkpointedMs >= CheckpointMs && _tracker.Snapshot() is { } sofar)
        {
            _checkpointedMs = _tracker.HeardMs;
            log.Add(sofar);
            SaveInBackground();
        }
    }

    /// <summary>The app is closing: the listen so far is added and everything saved before this returns.</summary>
    public void Flush(TimeSpan wait)
    {
        if (_tracker.Snapshot() is { } sofar)
            log.Add(sofar);

        _saving.Wait(wait);
        TrySave();
    }

    private void Record(Listen? ended)
    {
        if (_tracker.HeardMs < _checkpointedMs)
            _checkpointedMs = 0;

        if (ended is null)
            return;

        log.Add(ended);
        SaveInBackground();
        if (ended.IsPlay)
            PlayRecorded?.Invoke(this, ended);
    }

    private void SaveInBackground() =>
        _saving = _saving.ContinueWith(_ => TrySave(), TaskScheduler.Default);

    private void TrySave()
    {
        try
        {
            log.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Kept as unsaved: the next save writes it.
        }
    }
}
