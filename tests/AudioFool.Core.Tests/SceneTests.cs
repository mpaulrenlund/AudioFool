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
            Assert.True(shapes.Count <= 256);   // the director's list, so a frame allocates nothing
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

    [Fact]
    public void Kaleidoscope_turns_faster_on_the_kick()
    {
        // How far the folds turn in the 100 ms after a beat, and in the 100 ms before the next.
        var scene = new KaleidoscopeScene();
        scene.Start(new Random(3));
        var music = new FakeMusic();
        var values = new MilkValues();
        double after = 0, before = 0, last = double.NaN;
        for (var k = 0; k < 60 * 4; k++)
        {
            music.Step();
            scene.Frame(music.Input, values);
            var turned = double.IsNaN(last) ? 0 : Math.Abs(Math.IEEERemainder(values.Q[1] - last, 2 * Math.PI));
            last = values.Q[1];
            if (music.Input.Time < 1)
                continue;
            if (music.Input.SinceBeat < 0.1)
                after += turned;
            else if (music.Input.SinceBeat > 0.4)
                before += turned;
        }
        Assert.True(after > 4 * before, $"{after:0.000} after the beats, {before:0.000} before the next");
    }

    [Fact]
    public void Starfield_surges_and_every_star_stays_ahead()
    {
        var (after, before) = AroundABeat(new StarfieldScene(), v => v.Q[1]);
        Assert.True(after > 4 * before, $"streaks {after:0.000} on the beat, {before:0.000} before the next");

        var scene = new StarfieldScene();
        scene.Start(new Random(3));
        var music = new FakeMusic(intensity: 10);
        var values = new MilkValues();
        var shapes = new List<MilkShape>();
        for (var k = 0; k < 60 * 10; k++)
        {
            music.Step();
            scene.Frame(music.Input, values);
            shapes.Clear();
            scene.Shapes(music.Input, shapes);
            Assert.InRange(shapes.Count, 20, 150);
            Assert.All(shapes, s => Assert.True(double.IsFinite(s.X) && double.IsFinite(s.Y) && s.Rad is > 0 and <= 0.014));
        }
    }

    [Fact]
    public void Ink_falls_on_each_kick_and_as_much_of_it_at_any_frame_rate()
    {
        double Laid(double fps)
        {
            var scene = new InkScene();
            scene.Start(new Random(3));
            var music = new FakeMusic();
            var values = new MilkValues();
            var shapes = new List<MilkShape>();
            var clear = 1.0;   // what shows through the last drop's middle
            for (var k = 0; k < fps * 0.95; k++)   // one beat, at 0.5 s
            {
                music.Step(1 / fps);
                scene.Frame(music.Input, values);
                shapes.Clear();
                scene.Shapes(music.Input, shapes);
                Assert.True(shapes.Count is 0 or 3);
                if (shapes.Count > 0)
                    clear *= 1 - shapes[0].A / 1.3;
            }
            Assert.Equal(1, music.Input.BeatCount);
            return 1 - clear;
        }

        Assert.InRange(Laid(60), 0.9, 1);
        Assert.Equal(Laid(60), Laid(144), 0.05);
    }

    [Fact]
    public void Ribbons_swells_its_lines_and_throws_the_silk_on_the_kick()
    {
        var (scaleAfter, scaleBefore) = AroundABeat(new RibbonsScene(), v => v.WaveScale);
        var (flowAfter, flowBefore) = AroundABeat(new RibbonsScene(), v => v.Q[1]);
        Assert.True(scaleAfter > scaleBefore * 1.3, $"{scaleAfter:0.00}, {scaleBefore:0.00}");
        Assert.True(flowAfter > flowBefore * 3, $"{flowAfter:0.0000}, {flowBefore:0.0000}");
    }

    [Fact]
    public void Landscape_throws_up_its_hills_on_the_kick_and_flies_on_steadily()
    {
        var (after, before) = AroundABeat(new LandscapeScene(), v => v.Q[1]);
        Assert.True(after > before * 1.8, $"hills {after:0.00} on the beat, {before:0.00} before the next");

        // Whole rows plus the part of one never jump, forwards or back.
        var scene = new LandscapeScene();
        scene.Start(new Random(3));
        var music = new FakeMusic();
        var values = new MilkValues();
        var last = double.NaN;
        for (var k = 0; k < 60 * 5; k++)
        {
            music.Step();
            scene.Frame(music.Input, values);
            var at = values.Q[3] + values.Q[2];
            Assert.InRange(values.Q[2], 0, 1);
            if (!double.IsNaN(last))
                Assert.Equal(1.3 / 60, at - last, 6);
            last = at;
        }
    }

    [Fact]
    public void Crystal_swells_from_the_inside_out()
    {
        var scene = new CrystalScene();
        scene.Start(new Random(3));
        var music = new FakeMusic();
        var values = new MilkValues();
        var shapes = new List<MilkShape>();
        var peak = new double[7];
        var peakAt = new double[7];
        for (var k = 0; k < 60 * 3; k++)
        {
            music.Step();
            scene.Frame(music.Input, values);
            shapes.Clear();
            scene.Shapes(music.Input, shapes);
            if (music.Input.Time is < 2 or >= 2.5)
                continue;
            // Drawn from the outside in: the innermost is last.
            for (var i = 0; i < 7; i++)
            {
                var size = shapes[6 - i].Rad / (0.09 + 0.115 * i);
                if (size > peak[i])
                    (peak[i], peakAt[i]) = (size, music.Input.SinceBeat);
            }
        }

        Assert.All(peak, p => Assert.InRange(p, 1.1, 1.4));
        for (var i = 1; i < 7; i++)
            Assert.True(peakAt[i] >= peakAt[i - 1], $"layer {i} at {peakAt[i]:0.000} s, the one inside it at {peakAt[i - 1]:0.000} s");
        Assert.InRange(peakAt[6] - peakAt[0], 0.12, 0.22);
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
        Assert.Equal(scenes[(scenes.IndexOf(first) + 1) % scenes.Count], director.Current.Name);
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
    public void A_change_draws_both_warps_only_when_they_differ()
    {
        var scenes = new Scene[] { new TunnelScene(), new SmokeScene(), new InkScene() };
        var director = new SceneDirector(scenes, new Random(5));
        while (director.Current is not TunnelScene)
            director.Next();
        var frame = new MilkFrame();
        var music = new FakeMusic();
        void Run(double seconds)
        {
            for (var k = 0; k < seconds * 60; k++)
            {
                music.Step();
                director.Frame(music.Input, frame);
            }
        }

        Run(4);
        Assert.False(frame.BlendsWarp);
        Assert.Null(frame.WarpShader);

        director.Next();   // Smoke: both MilkDrop's own warp, one pass with the values blended
        Run(1);
        Assert.False(frame.BlendsWarp);

        Run(3);
        director.Next();   // Ink, with its own
        Run(1);
        Assert.True(frame.BlendsWarp);
        Assert.Equal(new InkScene().WarpShader, frame.WarpShader);
        Assert.Null(frame.LeavingWarpShader);

        Run(3);
        Assert.False(frame.BlendsWarp);
        Assert.NotNull(frame.WarpShader);
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void A_frame_draws_something_and_allocates_nothing(string name)
    {
        var director = new SceneDirector([Named(name)], new Random(5));
        var frame = new MilkFrame();
        frame.SetSize(1280, 720);
        var music = new FakeMusic();
        var drawn = 0;
        for (var k = 0; k < 120; k++)
        {
            music.Step();
            director.Frame(music.Input, frame);
            drawn += frame.Geometry.BlendCount + frame.Geometry.AdditiveCount;
        }

        // At some point in two seconds: Ink's drops only fall on a kick, and Landscape's
        // picture is all in its warp shader.
        Assert.True(drawn > 0 || name == "Landscape");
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
    public void A_streak_is_one_line_from_where_it_was_to_where_it_is()
    {
        var geometry = new MilkGeometry();
        geometry.SetSize(1000, 1000);
        geometry.Shape(new MilkShape { Streak = true, FromX = 0.25, FromY = 0.5, X = 0.75, Y = 0.5, Rad = 0.01, A = 1, A2 = 1, Additive = true }, 1);

        Assert.Equal(6, geometry.AdditiveCount);
        var xs = Enumerable.Range(0, 6).Select(v => geometry.Additive[v * MilkGeometry.Floats]).ToList();
        var ys = Enumerable.Range(0, 6).Select(v => geometry.Additive[v * MilkGeometry.Floats + 1]).ToList();
        Assert.Equal(-0.5, xs.Min(), 4);
        Assert.Equal(0.5, xs.Max(), 4);
        Assert.InRange(ys.Max(), 0.0099, 0.0121);   // 5 px of 1000, and the soft half pixel
        Assert.Equal(ys.Max(), -ys.Min(), 5);
    }

    [Fact]
    public void Ribbons_keeps_each_channel_in_its_own_half_at_the_usual_intensity()
    {
        var scene = new RibbonsScene();
        scene.Start(new Random(3));
        var music = new FakeMusic();
        var values = new MilkValues();
        for (var k = 0; k < 60 * 40; k++)
        {
            music.Step();
            scene.Frame(music.Input, values);
            // The wave reaches 0.5 at most, drawn half that times its scale; the lines sit half of wave_mystery out.
            Assert.True(0.25 * values.WaveScale < values.WaveMystery * 0.5, $"{values.WaveScale:0.00} at {values.WaveMystery:0.00}");
        }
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
