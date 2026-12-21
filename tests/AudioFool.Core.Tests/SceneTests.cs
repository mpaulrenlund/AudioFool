using AudioFool.Core.Analysis;
using AudioFool.Core.Playback;
using AudioFool.Core.Visualizer;

namespace AudioFool.Core.Tests;

public class SceneTests
{
    private const double Frame = 1.0 / 60;

    /// <summary>
    /// A made-up input: a beat every half second (on the frame it falls in), the kick
    /// dying away as the detector's does, music at its usual level with treble
    /// lifting now and then.
    /// </summary>
    private sealed class FakeMusic
    {
        public readonly SceneInput Input = new();
        private double _lastBeat = double.NegativeInfinity;

        public FakeMusic(int intensity = LiveSpectrum.DefaultIntensity) => Input.Intensity = intensity;

        public void Step(double seconds = Frame)
        {
            var i = Input;
            var before = i.Time;
            i.Seconds = seconds;
            i.Time += seconds;
            i.Frame++;
            i.Heard = true;
            i.Bass = i.Mid = 1;
            i.Treb = 1 + Math.Max(0, Math.Sin(i.Time * 3));
            i.Vol = (i.Bass + i.Mid + i.Treb) / 3;
            i.BassAtt = i.MidAtt = i.TrebAtt = i.VolAtt = 1;

            var beatAt = Math.Floor(i.Time * 2) / 2;
            i.Beat = beatAt > before && beatAt > _lastBeat;
            if (i.Beat)
            {
                _lastBeat = beatAt;
                i.BeatCount++;
                i.Strength = 0.8;
            }
            i.SinceBeat = i.Time - _lastBeat;
            i.Kick = double.IsInfinity(i.SinceBeat) ? 0 : Math.Exp(-i.SinceBeat / BeatDetector.KickSeconds);
            i.KickSoft = i.Kick;
            i.Punch = i.Kick * SceneInput.Gain(i.Intensity);
            for (var s = 0; s < SceneInput.WaveSamples; s++)
                i.WaveLeft[s] = i.WaveRight[s] = (float)(0.4 * Math.Sin(s * 0.1 + i.Time));
        }
    }

    public static TheoryData<string> Scenes => new(Scene.All().Select(s => s.Name));

    private static Scene Named(string name) => Scene.All().Single(s => s.Name == name);

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Every_scene_stays_calm_even_at_10(string name)
    {
        var scene = Named(name);
        scene.Start(new Random(3));
        var music = new FakeMusic(intensity: 10);
        var values = new MilkValues();
        var shapes = new List<MilkShape>();

        for (var k = 0; k < 60 * 20; k++)
        {
            music.Step();
            values.Reset();
            scene.Frame(music.Input, values);
            shapes.Clear();
            scene.Shapes(music.Input, shapes);

            Assert.InRange(values.Zoom, 0.98, 1.25);
            Assert.InRange(Math.Abs(values.Rot), 0, 0.01);
            Assert.InRange(values.Decay, 0.9, 0.995);
            Assert.InRange(values.Gamma, 1, 2.5);
            Assert.InRange(values.WaveA, 0, 1);
            Assert.InRange(Math.Abs(values.Dx) + Math.Abs(values.Dy), 0, 0.003);
            Assert.InRange(values.Q[0], 0, 2.5);
            Assert.All(shapes, s => Assert.InRange(s.BorderA + s.A, 0, 1.5));
            Assert.True(shapes.Count <= 64);
        }
    }

    /// <summary>A value just after a beat and just before the next, the music otherwise the same.</summary>
    private static (double After, double Before) AroundABeat(Scene scene, Func<MilkValues, double> read, int intensity = 5)
    {
        scene.Start(new Random(3));
        var music = new FakeMusic(intensity);
        var values = new MilkValues();
        double after = double.NaN, before = double.NaN;
        for (var k = 0; k < 60 * 4; k++)
        {
            music.Step();
            values.Reset();
            scene.Frame(music.Input, values);
            if (music.Input.Time > 2 && music.Input.Beat)
                after = read(values);
            else if (!double.IsNaN(after) && music.Input.SinceBeat > 0.45)
            {
                before = read(values);
                break;
            }
        }
        return (after, before);
    }

    [Fact]
    public void Tunnel_surges_on_the_kick_harder_with_intensity()
    {
        var (after, before) = AroundABeat(new TunnelScene(), v => v.Zoom);
        Assert.True(after > before + 0.03, $"zoom {after:0.000} on the beat, {before:0.000} before the next");

        var (calm, _) = AroundABeat(new TunnelScene(), v => v.Zoom, intensity: 1);
        var (lively, _) = AroundABeat(new TunnelScene(), v => v.Zoom, intensity: 10);
        Assert.True(calm < after && after < lively, $"{calm:0.000} < {after:0.000} < {lively:0.000}");
    }

    [Fact]
    public void Smoke_lifts_its_light_on_the_kick()
    {
        var (after, before) = AroundABeat(new SmokeScene(), v => v.Q[0]);
        Assert.True(after > before * 1.2, $"q1 {after:0.00} on the beat, {before:0.00} before the next");
    }

    [Fact]
    public void Smoke_s_ripple_runs_outwards()
    {
        var scene = new SmokeScene();
        scene.Start(new Random(3));
        var music = new FakeMusic();
        var values = new MilkValues();
        while (!(music.Input.Time > 2 && music.Input.Beat))
        {
            music.Step();
            scene.Frame(music.Input, values);
        }
        for (var k = 0; k < 12; k++)   // 0.2 s on
        {
            music.Step();
            scene.Frame(music.Input, values);
        }

        double ZoomAt(double rad)
        {
            var m = new VertexMotion { Zoom = 1 };
            scene.Move(ref m, new VertexPoint(0.5, 0.5, rad, 0));
            return m.Zoom - 1;
        }

        var ring = music.Input.SinceBeat * 1.2;
        Assert.True(ZoomAt(ring) > 0.005, $"{ZoomAt(ring):0.0000} at the ring");
        Assert.True(ZoomAt(ring) > 10 * ZoomAt(ring + 0.5));
        Assert.True(ZoomAt(ring) > 10 * ZoomAt(0));
    }

    [Fact]
    public void Rings_releases_a_ring_on_each_kick()
    {
        var scene = new RingsScene();
        scene.Start(new Random(3));
        var music = new FakeMusic();
        var values = new MilkValues();
        var shapes = new List<MilkShape>();
        int Rings() => shapes.Count(s => s.Sides == 72);

        var counts = new List<int>();
        for (var k = 0; k < 60 * 3 + 10; k++)
        {
            music.Step();
            scene.Frame(music.Input, values);
            shapes.Clear();
            scene.Shapes(music.Input, shapes);
            if (music.Input.Beat)
                counts.Add(Rings());
        }

        // A ring lasts 1.6 s: on each beat one more, up to four at once.
        Assert.Equal([1, 2, 3, 4, 4, 4], counts);
    }

    // ------------------------------------------------------------ the director

    private static (SceneDirector Director, MilkFrame Frame, FakeMusic Music) Directed(int seed = 5)
    {
        var director = new SceneDirector(Scene.All(), new Random(seed));
        var frame = new MilkFrame();
        frame.SetSize(1280, 720);
        return (director, frame, new FakeMusic());
    }

    [Fact]
    public void A_scene_changes_about_once_a_minute_on_a_beat_and_blends_over_three_seconds()
    {
        var (director, frame, music) = Directed();
        var first = director.Current;
        double changedAt = -1;
        var beatAtChange = false;
        for (var k = 0; k < 60 * 75 && changedAt < 0; k++)
        {
            music.Step();
            director.Frame(music.Input, frame);
            if (director.Current != first)
            {
                changedAt = music.Input.Time;
                beatAtChange = music.Input.Beat;
            }
        }

        Assert.InRange(changedAt, 50, 70.6);
        Assert.True(beatAtChange);
        Assert.Same(first, director.Leaving);

        for (var k = 0; k < 60 * 3 + 2; k++)
        {
            music.Step();
            director.Frame(music.Input, frame);
        }
        Assert.Null(director.Leaving);
        Assert.Equal(1, director.Blend);
    }

    [Fact]
    public void Without_beats_a_change_waits_four_seconds_at_most()
    {
        var (director, frame, _) = Directed();
        var first = director.Current;
        var quiet = new SceneInput { Seconds = Frame };
        double changedAt = -1;
        for (var k = 0; k < 60 * 80 && changedAt < 0; k++)
        {
            quiet.Time += Frame;
            director.Frame(quiet, frame);
            if (director.Current != first)
                changedAt = quiet.Time;
        }

        Assert.InRange(changedAt, 54, 74.1);
    }

    [Fact]
    public void Right_and_Left_change_at_once_and_the_values_blend()
    {
        var (director, frame, music) = Directed(seed: 1);
        var scenes = Scene.All().Select(s => s.Name).ToList();
        var first = director.Current.Name;

        music.Step();
        director.Frame(music.Input, frame);
        director.Next();
        Assert.Equal(scenes[(scenes.IndexOf(first) + 1) % 3], director.Current.Name);
        Assert.Equal(first, director.Leaving!.Name);

        // Halfway through, each value lies between the two scenes'.
        for (var k = 0; k < 90; k++)
        {
            music.Step();
            director.Frame(music.Input, frame);
        }
        var (a, b) = (frame.LeavingValues.Decay, frame.SceneValues.Decay);
        Assert.InRange(frame.Values.Decay, Math.Min(a, b) - 1e-9, Math.Max(a, b) + 1e-9);
        Assert.InRange(director.Blend, 0.45, 0.55);

        director.Back();
        Assert.Equal(first, director.Current.Name);
    }

    [Fact]
    public void A_frame_draws_something_and_allocates_nothing()
    {
        var (director, frame, music) = Directed();
        for (var k = 0; k < 120; k++)
        {
            music.Step();
            director.Frame(music.Input, frame);
        }

        Assert.True(frame.Geometry.BlendCount + frame.Geometry.AdditiveCount > 0);
        Assert.Equal(0, Allocations.Fewest(() =>
        {
            for (var k = 0; k < 30; k++)
            {
                music.Step();
                director.Frame(music.Input, frame);
            }
        }));
    }

    // ------------------------------------------------------------ geometry

    [Fact]
    public void A_shape_is_a_fan_and_a_border_and_weight_0_is_nothing()
    {
        var geometry = new MilkGeometry();
        geometry.SetSize(1000, 1000);
        var shape = new MilkShape { Sides = 6, X = 0.5, Y = 0.5, Rad = 0.5, A = 1, A2 = 1, BorderA = 1, Additive = true };

        geometry.Shape(shape, 1);
        Assert.Equal(6 * 3 + 6 * 6, geometry.AdditiveCount);
        Assert.Equal(0, geometry.BlendCount);

        geometry.Clear();
        geometry.Shape(shape, 0);
        Assert.Equal(0, geometry.AdditiveCount);
    }

    [Fact]
    public void The_ring_wave_is_round_on_a_wide_picture()
    {
        var geometry = new MilkGeometry();
        geometry.SetSize(1600, 900);
        var values = new MilkValues { WaveMode = 0, WaveA = 1, WaveMystery = -0.25, AdditiveWave = true };
        var silent = new SceneInput();

        geometry.Wave(values, silent, 0, 1);

        // Every vertex 0.25 from the middle once x is put back in proportion, give or take the line's width.
        var f = geometry.Additive;
        for (var v = 0; v < geometry.AdditiveCount; v++)
        {
            var x = f[v * MilkGeometry.Floats] * 1600 / 900.0;
            var y = f[v * MilkGeometry.Floats + 1];
            Assert.InRange(Math.Sqrt(x * x + y * y), 0.25 - 0.01, 0.25 + 0.01);
        }
        Assert.True(geometry.AdditiveCount >= 287 * 6);
    }

    // ------------------------------------------------------------ the inputs

    /// <summary>A tap holding the drum loop: each read is the window ending that far past "now".</summary>
    private sealed class LoopTap
    {
        public double Now;

        public bool Read(float[] destination, TapFormat format, int ahead)
        {
            var frames = destination.Length / format.Channels;
            var end = (long)Math.Round(Now * format.SampleRate) + ahead;
            for (var f = 0; f < frames; f++)
            {
                var v = Drums.Loop(end - frames + f);
                for (var c = 0; c < format.Channels; c++)
                    destination[f * format.Channels + c] = v;
            }
            return true;
        }
    }

    [Fact]
    public void The_inputs_find_the_beat_and_the_wave_through_the_feed()
    {
        var tap = new LoopTap();
        var inputs = new VisualizerInputs(new VisualizerFeed(() => new TapFormat(44100, 2), tap.Read)) { Intensity = 5 };
        inputs.Feed.LeadSeconds = 0.02;
        var beats = new List<double>();
        var loudest = 0f;
        for (var k = 1; k <= 60 * 4; k++)
        {
            tap.Now = k * Frame;
            inputs.Next(Frame, listening: true);
            if (inputs.Input.Beat)
                beats.Add(tap.Now + 0.02 - inputs.Input.SinceBeat);
            loudest = Math.Max(loudest, inputs.Input.WaveLeft.Max(Math.Abs));
        }

        // The beats land on the kicks (0.5, 1.0, ...), seen 20 ms ahead.
        Assert.InRange(beats.Count, 7, 8);
        Assert.All(beats.Where(b => b > 0.4), b => Assert.InRange(b - Math.Round(b * 2) / 2, -0.002, 0.025));
        Assert.InRange(loudest, 0.45, 0.501);
        Assert.Equal(1.0, inputs.Input.Punch / Math.Max(inputs.Input.Kick, 1e-9), 6);
    }
}
