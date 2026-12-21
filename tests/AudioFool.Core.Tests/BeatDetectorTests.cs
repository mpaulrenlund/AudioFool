using AudioFool.Core.Visualizer;

namespace AudioFool.Core.Tests;

public class BeatDetectorTests
{
    /// <summary>Each kick from 0.5 s on found once, within 25 ms after it starts; nothing else.</summary>
    /// <param name="late">How much later a beat may be reported, beyond the 25 ms: a stepped clock's step.</param>
    private static void AssertEveryKickOnce(List<double> beats, double seconds, double late = 0)
    {
        var kicks = new List<double>();
        for (var t = 0.5; t < seconds - 0.05; t += 1 / Drums.BeatsPerSecond)
            kicks.Add(t);

        var found = beats.Where(b => b >= 0.45).ToList();
        Assert.Equal(kicks.Count, found.Count);
        for (var i = 0; i < kicks.Count; i++)
            Assert.InRange(found[i] - kicks[i], -0.002, 0.025 + late);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(30)]
    public void Each_kick_is_found_once_and_on_time(double fps)
    {
        var beats = Drums.Beats(new BeatDetector(Drums.Rate), Drums.Loop, fps, 10);

        AssertEveryKickOnce(beats, 10);
    }

    [Fact]
    public void Uneven_frames_change_nothing()
    {
        var beats = Drums.Beats(new BeatDetector(Drums.Rate), Drums.Loop, 60, 10, jitter: 0.004);

        AssertEveryKickOnce(beats, 10);
    }

    [Theory]
    [InlineData(144, 0.010)]
    [InlineData(60, 0.010)]
    [InlineData(144, 0.005)]
    public void A_clock_that_moves_in_steps_changes_nothing(double fps, double step)
    {
        // Bit-Perfect: the device takes its sound a period at a time, so what is
        // heard moves in steps while the frames' own time runs on smoothly.
        var beats = Drums.Beats(new BeatDetector(Drums.Rate), Drums.Loop, fps, 10, step: step);

        AssertEveryKickOnce(beats, 10, late: step);
    }

    [Fact]
    public void Kicks_under_loud_chords_are_still_found()
    {
        var beats = Drums.Beats(new BeatDetector(Drums.Rate), f => Drums.Kick(f) + Drums.Pads(f, level: 0.25), 60, 10);

        AssertEveryKickOnce(beats, 10);
    }

    [Fact]
    public void Hi_hats_and_chords_alone_are_no_beat()
    {
        var beats = Drums.Beats(new BeatDetector(Drums.Rate), f => Drums.Hats(f) + Drums.Pads(f, level: 0.2), 60, 10);

        Assert.Empty(beats);
    }

    [Fact]
    public void A_steady_bass_note_is_at_most_one_beat()
    {
        // Half a second of silence, then a held 60 Hz note.
        float Note(long f) => f < Drums.Rate / 2 ? 0 : (float)(0.4 * Math.Sin(2 * Math.PI * 60 * f / Drums.Rate));

        var beats = Drums.Beats(new BeatDetector(Drums.Rate), Note, 60, 6);

        Assert.True(beats.Count <= 1, $"{beats.Count} beats");
    }

    [Fact]
    public void Silence_is_no_beat()
    {
        Assert.Empty(Drums.Beats(new BeatDetector(Drums.Rate), _ => 0f, 60, 3));
    }

    [Fact]
    public void Paused_the_kick_dies_away_and_the_stream_starts_again()
    {
        var detector = new BeatDetector(Drums.Rate);
        Drums.Beats(detector, Drums.Loop, 60, 3);
        var count = detector.Count;

        var window = new float[4096];
        for (var i = 0; i < 60; i++)
        {
            detector.Update(window, 2, 1024, 1.0 / 60, heard: false);
            Assert.False(detector.Beat);
        }
        Assert.True(detector.Kick < 0.01);
        Assert.Equal(count, detector.Count);

        // The music comes back: the kicks are found again.
        var beats = Drums.Beats(detector, Drums.Loop, 60, 4, from: 10);
        Assert.InRange(beats.Count, 6, 8);
    }

    [Fact]
    public void The_kick_jumps_and_dies_away_and_the_soft_one_swells()
    {
        var detector = new BeatDetector(Drums.Rate);
        var window = new float[4096];
        double kickAtBeat = 0, softAtBeat = 0, kickLater = 0, softLater = 0;
        var frames = 0;
        for (var k = 1; k <= 60 * 3; k++)
        {
            var t = k / 60.0;
            var centre = (long)Math.Round(t * Drums.Rate);
            for (var i = 0; i < 2048; i++)
                window[i * 2] = window[i * 2 + 1] = Drums.Loop(centre - 1024 + i);
            detector.Update(window, 2, 1024, 1.0 / 60, heard: true);
            if (detector.Beat && t > 1)
            {
                kickAtBeat = detector.Kick;
                softAtBeat = detector.KickSoft;
                frames = 0;
            }
            else if (kickAtBeat > 0 && ++frames == 4)
            {
                kickLater = detector.Kick;
                softLater = detector.KickSoft;
                break;
            }
        }

        Assert.InRange(kickAtBeat, 0.85, 1);
        Assert.True(softAtBeat < kickAtBeat * 0.6, $"soft {softAtBeat:0.00} at the beat");
        Assert.InRange(kickLater, 0.5, 0.75);             // 67 ms on: e^(-0.067/0.15)
        Assert.InRange(softLater, kickLater - 0.1, kickLater + 0.01);
    }

    [Fact]
    public void An_update_allocates_nothing()
    {
        var detector = new BeatDetector(Drums.Rate);
        var window = new float[4096];
        for (var i = 0; i < 2048; i++)
            window[i * 2] = window[i * 2 + 1] = Drums.Loop(i);

        Assert.Equal(0, Allocations.Fewest(() =>
        {
            for (var i = 0; i < 50; i++)
                detector.Update(window, 2, 1024, 1.0 / 60, heard: i % 7 != 0);
        }));
    }
}
