using AudioFool.Core.Models;

namespace AudioFool.Core.History;

/// <summary>
/// Turns playback into <see cref="Listen"/>s: how long each song was heard, from
/// the audio position, not the clock. Only small forward steps count, so a seek
/// forward is not listening and a pause or the machine sleeping adds nothing; a
/// jump back to the first seconds ends the listen and starts another, which is
/// how a Repeat One loop and a Previous that restarts the song are recognised,
/// since the engine raises no event for either.
/// <para>
/// Every listen of at least <see cref="ListenRules.MinimumRecordedMs"/> is
/// handed back when it ends, played or not: skipped songs' seconds still count
/// as minutes listened. <see cref="Snapshot"/> gives the listen so far, so a
/// listen in progress can be saved before it ends.
/// </para>
/// <para>Pure and clock-free: every time comes in as an argument.</para>
/// </summary>
public sealed class ListenTracker(string device)
{
    /// <summary>
    /// The largest position step counted as listening. Ticks come every 250 ms;
    /// this leaves room for a busy UI thread while still treating a short skip
    /// forward as a seek.
    /// </summary>
    public static readonly TimeSpan MaxStep = TimeSpan.FromSeconds(3);

    /// <summary>A jump back to before this point starts a new listen.</summary>
    public static readonly TimeSpan RestartWindow = TimeSpan.FromSeconds(3);

    private Track? _track;
    private TimeSpan _length;
    private long _heardMs;
    private TimeSpan _lastPosition;
    private DateTimeOffset _startedAt;

    public Track? Current => _track;

    public long HeardMs => _heardMs;

    /// <summary>
    /// A song began from the start. Returns the listen it ended, if any.
    /// <para>
    /// The same file starting again before it has become a play carries on the
    /// listen: switching output mode reopens the song through the ordinary
    /// track-change path, and that should not split the listen in two.
    /// </para>
    /// </summary>
    public Listen? Start(Track track, TimeSpan length, DateTimeOffset now)
    {
        if (_track is not null && SameFile(_track, track)
            && !ListenRules.IsPlay(_heardMs, LengthMs(_length)))
        {
            _track = track;
            _length = length;
            _lastPosition = TimeSpan.Zero;
            return null;
        }

        var ended = Finish();
        _track = track;
        _length = length;
        _lastPosition = TimeSpan.Zero;
        _heardMs = 0;
        _startedAt = now;
        return ended;
    }

    /// <summary>Playback stopped. Returns the listen it ended, if any.</summary>
    public Listen? Stop()
    {
        var ended = Finish();
        _track = null;
        _heardMs = 0;
        return ended;
    }

    /// <summary>The playing file's tags were saved mid-song: the listen carries the new ones.</summary>
    public bool Retag(Track track)
    {
        if (_track is null || !SameFile(_track, track))
            return false;

        _track = track;
        return true;
    }

    /// <summary>
    /// The heard position, a few times a second while playing. Returns the
    /// listen that ended when the song jumped back to its start.
    /// </summary>
    public Listen? Advance(TimeSpan position, DateTimeOffset now)
    {
        if (_track is null)
            return null;

        var step = position - _lastPosition;
        Listen? ended = null;

        if (step < TimeSpan.Zero)
        {
            if (position < RestartWindow && _lastPosition >= RestartWindow)
            {
                ended = Finish();
                _heardMs = (long)position.TotalMilliseconds;
                _startedAt = now - position;
            }
        }
        else if (step <= MaxStep)
        {
            _heardMs += (long)step.TotalMilliseconds;
        }

        _lastPosition = position;
        return ended;
    }

    /// <summary>The listen so far, or null when too little has been heard to record.</summary>
    public Listen? Snapshot() =>
        _track is { } track && _heardMs >= ListenRules.MinimumRecordedMs
            ? Listen.From(track, device, _startedAt, _length, _heardMs)
            : null;

    private Listen? Finish() => Snapshot();

    private static long LengthMs(TimeSpan length) => length > TimeSpan.Zero ? (long)length.TotalMilliseconds : 0;

    private static bool SameFile(Track a, Track b) =>
        string.Equals(a.FilePath, b.FilePath, StringComparison.OrdinalIgnoreCase);
}
