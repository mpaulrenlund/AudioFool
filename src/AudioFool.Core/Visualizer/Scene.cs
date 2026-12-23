namespace AudioFool.Core.Visualizer;

/// <summary>
/// One of the visualizer's pictures, written as a MilkDrop preset is: each frame it
/// sets MilkDrop's per-frame values (<see cref="Frame"/>), may move grid points one
/// by one (<see cref="Move"/>, MilkDrop's per-vertex equations), adds custom shapes
/// (<see cref="Shapes"/>) and may bring its own warp and composite shaders in
/// MilkDrop 2's form (<see cref="WarpShader"/>, <see cref="CompShader"/>). AudioFool's own scenes are built round the kick
/// drum (<see cref="SceneInput.Punch"/>) and kept calm.
/// </summary>
public abstract class Scene : IVertexMotion
{
    /// <summary>Its name, for the log and ThemeLab; never shown.</summary>
    public abstract string Name { get; }

    /// <summary>Whether <see cref="Move"/> changes grid points one by one.</summary>
    public virtual bool MovesVertices => false;

    /// <summary>
    /// A MilkDrop 2 warp shader ("shader_body { ... }"): how the last frame is laid
    /// back into this one, or null for MilkDrop's own (moved by the grid, faded by
    /// decay). It runs every frame on its own result, so anything it does a little of
    /// must be scaled by _frames (this frame in 60ths of a second) or use _decay
    /// (decay over this frame), or it would run faster on a faster screen.
    /// </summary>
    public virtual string? WarpShader => null;

    /// <summary>A MilkDrop 2 comp shader ("shader_body { ... }"), or null for MilkDrop's own composite.</summary>
    public virtual string? CompShader => null;

    /// <summary>Each time it comes on: a fresh colour and turn, so it never looks quite the same twice.</summary>
    public virtual void Start(Random random)
    {
    }

    /// <summary>This frame's values, starting from MilkDrop's defaults.</summary>
    public abstract void Frame(SceneInput input, MilkValues v);

    /// <summary>This frame's custom shapes, after <see cref="Frame"/>.</summary>
    public virtual void Shapes(SceneInput input, List<MilkShape> shapes)
    {
    }

    public virtual void Move(ref VertexMotion m, in VertexPoint p)
    {
    }

    /// <summary>AudioFool's scenes, a fresh set.</summary>
    public static Scene[] All() =>
    [
        new TunnelScene(), new SmokeScene(), new RingsScene(),
        new KaleidoscopeScene(), new StarfieldScene(), new InkScene(),
        new RibbonsScene(), new LandscapeScene(), new CrystalScene(),
    ];

    /// <summary>A colour handed to the scene's shaders in three q values from <paramref name="at"/> (0 is q1).</summary>
    protected static void SetColour(MilkValues v, int at, (double R, double G, double B) colour) =>
        (v.Q[at], v.Q[at + 1], v.Q[at + 2]) = colour;

    /// <summary>A colour from hue (0 to 1, wrapping), saturation and value.</summary>
    protected static (double R, double G, double B) Hsv(double hue, double saturation, double value)
    {
        hue -= Math.Floor(hue);
        var sector = (int)(hue * 6);
        var f = hue * 6 - sector;
        var p = value * (1 - saturation);
        var q = value * (1 - saturation * f);
        var t = value * (1 - saturation * (1 - f));
        return (sector % 6) switch
        {
            0 => (value, t, p),
            1 => (q, value, p),
            2 => (p, value, t),
            3 => (p, q, value),
            4 => (t, p, value),
            _ => (value, p, q),
        };
    }
}

/// <summary>
/// Tunnel: the picture flows towards you through a ring made of the waveform. Each
/// kick speeds up the zoom, the outer parts most, and swells the ring; then it eases
/// back. A slow turn, a slight wobble, the colour drifting round the wheel.
/// </summary>
public sealed class TunnelScene : Scene
{
    private double _hue;
    private double _spin = 1;
    private double _punch;

    public override string Name => "Tunnel";

    public override bool MovesVertices => true;

    public override void Start(Random random)
    {
        _hue = random.NextDouble();
        _spin = random.Next(2) == 0 ? -1 : 1;
    }

    public override void Frame(SceneInput input, MilkValues v)
    {
        var t = input.Time;
        _punch = Math.Min(input.Punch, 3);

        v.Zoom = 1.008 + 0.045 * _punch;
        v.ZoomExp = 1.06;
        v.Rot = _spin * (0.0025 + 0.0015 * Math.Sin(t * 0.07));
        v.Warp = 0.12 + 0.08 * Math.Sin(t * 0.13);
        v.WarpAnimSpeed = 0.6;
        v.WarpScale = 1.8;
        v.Decay = 0.955;
        v.Gamma = 1.4;
        v.DarkenCenter = true;
        v.MvA = 0;

        v.WaveMode = 0;
        v.WaveX = 0.5;
        v.WaveY = 0.5;
        v.WaveScale = 0.7 + 0.5 * _punch;
        v.WaveMystery = -0.3 + 0.08 * _punch;
        v.WaveSmoothing = 0.6;
        v.WaveA = Math.Clamp(0.5 + 0.35 * input.KickSoft, 0, 1);
        (v.WaveR, v.WaveG, v.WaveB) = Hsv(_hue + t / 45, 0.55, 1);
        v.WaveBrighten = false;
        v.AdditiveWave = true;
        v.WaveThick = true;
    }

    /// <summary>On a kick the edges surge more than the middle: depth.</summary>
    public override void Move(ref VertexMotion m, in VertexPoint p) => m.Zoom += 0.015 * _punch * p.Rad;
}

/// <summary>
/// Smoke: a slow, swirling glow drifting upwards, with a thin waveform through it.
/// Each kick pushes the smoke gently outwards, sends a ripple out from the middle
/// and lifts the light, rising over 30 ms so it swells rather than flashes. Its own composite adds a soft glow
/// (MilkDrop 2's blur).
/// </summary>
public sealed class SmokeScene : Scene
{
    private double _hue;
    private double _rippleRadius;
    private double _rippleAmount;

    public override string Name => "Smoke";

    public override bool MovesVertices => true;

    /// <summary>
    /// The picture plus its blur, through a soft knee so bright smoke never turns flat
    /// white, brightened by q1: the lift shows in the bright parts too.
    /// </summary>
    public override string CompShader => """
        shader_body
        {
            float3 c = tex2D(sampler_main, uv).xyz * 0.9 + GetBlur1(uv) * 0.6;
            ret = 1 - exp(-c * q1 * 1.6);
        }
        """;

    public override void Start(Random random) => _hue = random.NextDouble();

    public override void Frame(SceneInput input, MilkValues v)
    {
        var t = input.Time;
        var gain = SceneInput.Gain(input.Intensity);

        // A gentle push outwards on each kick, under the ripple.
        v.Zoom = 1.002 + 0.012 * Math.Min(input.Punch, 3);
        v.Rot = 0.0012 * Math.Sin(t * 0.031);
        v.Warp = 0.9 + 0.3 * Math.Sin(t * 0.047);
        v.WarpAnimSpeed = 0.3;
        v.WarpScale = 2.3;
        v.Dx = 0.0005 * Math.Sin(t * 0.021);
        v.Dy = -0.0009;
        v.Decay = 0.965;
        v.MvA = 0;

        v.WaveMode = 6;
        v.WaveY = 0.32 + 0.1 * Math.Sin(t * 0.11);
        v.WaveMystery = 0.15 * Math.Sin(t * 0.05);
        v.WaveScale = 0.25;
        v.WaveSmoothing = 0.9;
        v.WaveA = Math.Clamp(0.12 + 0.35 * input.KickSoft, 0, 1);
        (v.WaveR, v.WaveG, v.WaveB) = Hsv(_hue + 0.08 * Math.Sin(t * 0.02), 0.45, 1);
        v.WaveBrighten = false;
        v.AdditiveWave = true;

        // q1: the light, lifted by the kick.
        v.Q[0] = 1 + 0.6 * Math.Min(input.KickSoft * gain, 1.6);

        // The ripple: a ring of extra zoom running out from the middle after a beat.
        var since = input.SinceBeat;
        if (since < 1.2)
        {
            _rippleRadius = since * 1.2;
            _rippleAmount = 0.08 * input.Strength * gain * Math.Exp(-since * 2.2);
        }
        else
        {
            _rippleAmount = 0;
        }
    }

    public override void Move(ref VertexMotion m, in VertexPoint p)
    {
        if (_rippleAmount <= 0)
            return;
        var d = (p.Rad - _rippleRadius) / 0.12;
        m.Zoom += _rippleAmount * Math.Exp(-d * d);
    }
}

/// <summary>
/// Rings: a dark field where each kick releases a ring that spreads and fades,
/// while the whole picture turns slowly, so the trails curl. A soft glow in the
/// middle swells with the kick; the treble adds sparkle.
/// </summary>
public sealed class RingsScene : Scene
{
    private const int MaxRings = 8;
    private const double RingSeconds = 1.6;
    private const int Sparkles = 16;
    private const double SparkleSeconds = 0.12;

    private readonly double[] _ringStart = new double[MaxRings];
    private readonly double[] _ringHue = new double[MaxRings];
    private readonly double[] _ringStrength = new double[MaxRings];
    private readonly double[] _sparkleX = new double[Sparkles];
    private readonly double[] _sparkleY = new double[Sparkles];
    private Random _random = new(1);
    private double _hue;
    private double _spin = 1;
    private int _nextRing;
    private double _sparkleAt = double.NegativeInfinity;

    public RingsScene() => Array.Fill(_ringStart, double.NegativeInfinity);

    public override string Name => "Rings";

    public override void Start(Random random)
    {
        _random = new Random(random.Next());
        _hue = random.NextDouble();
        _spin = random.Next(2) == 0 ? -1 : 1;
        Array.Fill(_ringStart, double.NegativeInfinity);
        _sparkleAt = double.NegativeInfinity;
    }

    public override void Frame(SceneInput input, MilkValues v)
    {
        v.Zoom = 1.0 + 0.004 * input.KickSoft;
        v.Rot = _spin * 0.0035;
        v.Warp = 0.05;
        v.WarpAnimSpeed = 0.5;
        v.Decay = 0.93;
        v.Gamma = 1.8;
        v.WaveA = 0;
        v.MvA = 0;

        if (input.Beat)
        {
            _ringStart[_nextRing] = input.Time - Math.Min(input.SinceBeat, 0.25);
            _ringHue[_nextRing] = _hue + 0.07 * input.BeatCount;
            _ringStrength[_nextRing] = input.Strength;
            _nextRing = (_nextRing + 1) % MaxRings;
        }
    }

    public override void Shapes(SceneInput input, List<MilkShape> shapes)
    {
        var t = input.Time;
        var gain = SceneInput.Gain(input.Intensity);

        for (var i = 0; i < MaxRings; i++)
        {
            var age = t - _ringStart[i];
            if (age < 0 || age > RingSeconds)
                continue;
            var p = age / RingSeconds;
            var (r, g, b) = Hsv(_ringHue[i], 0.5, 1);
            var alpha = (1 - p) * (1 - p) * (0.5 + 0.5 * _ringStrength[i]) * Math.Min(1, 0.55 + 0.45 * gain);
            shapes.Add(new MilkShape
            {
                Sides = 72, X = 0.5, Y = 0.5, Rad = 0.05 + 0.75 * (1 - (1 - p) * (1 - p)),
                BorderR = r, BorderG = g, BorderB = b, BorderA = alpha,
                Thick = true, Additive = true,
            });
        }

        // The glow in the middle.
        var (gr, gg, gb) = Hsv(_hue + t / 60, 0.4, 1);
        shapes.Add(new MilkShape
        {
            Sides = 48, X = 0.5, Y = 0.5, Rad = 0.08 + 0.06 * Math.Min(input.Punch, 3),
            R = gr, G = gg, B = gb, A = 0.22 * Math.Min(input.KickSoft * gain, 1.5),
            R2 = gr, G2 = gg, B2 = gb, A2 = 0,
            Additive = true,
        });

        // Sparkle from the treble, in new places every 120 ms.
        var sparkle = Math.Clamp((input.Treb - 1) * 0.6, 0, 0.5);
        if (sparkle <= 0.01)
            return;
        if (t - _sparkleAt > SparkleSeconds)
        {
            _sparkleAt = t;
            for (var i = 0; i < Sparkles; i++)
            {
                _sparkleX[i] = 0.1 + 0.8 * _random.NextDouble();
                _sparkleY[i] = 0.1 + 0.8 * _random.NextDouble();
            }
        }
        var (sr, sg, sb) = Hsv(_hue + 0.5, 0.2, 1);
        for (var i = 0; i < Sparkles; i++)
            shapes.Add(new MilkShape
            {
                Sides = 4, X = _sparkleX[i], Y = _sparkleY[i], Rad = 0.006,
                R = sr, G = sg, B = sb, A = sparkle, R2 = sr, G2 = sg, B2 = sb, A2 = sparkle,
                Additive = true,
            });
    }
}
