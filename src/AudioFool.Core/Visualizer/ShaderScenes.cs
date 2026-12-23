namespace AudioFool.Core.Visualizer;

// The second set of scenes (session 96). Each has a warp shader of its own, so it lays
// the last frame down its own way (turning its colours, stretching it, letting it run)
// rather than being the same trails in another shape. As in the first three: q1 is the
// light, which rises softly (KickSoft), and motion follows Punch, held to a limit so
// intensity 10 stays calm.

/// <summary>
/// Kaleidoscope: soft lights and the waveform in one thin wedge of the picture, which is
/// mirrored all the way round the middle. Each kick turns the folds and swells the lights;
/// the trails drift through the colours as they fade.
/// </summary>
public sealed class KaleidoscopeScene : Scene
{
    private const int Lights = 9;
    private static readonly int[] Wedges = [6, 8, 10];

    private readonly double[] _phase = new double[Lights * 2];
    private double _hue;
    private double _spin = 1;
    private double _turn;
    private int _wedges = 8;

    public override string Name => "Kaleidoscope";

    /// <summary>The trails' hue turned a little each frame, about the grey axis.</summary>
    public override string WarpShader => """
        shader_body
        {
            float3 c = tex2D(sampler_main, uv).xyz;
            float turn = 0.022 * _frames;
            float3 grey = 0.57735;
            c = c * cos(turn) + cross(grey, c) * sin(turn) + grey * dot(grey, c) * (1 - cos(turn));
            ret = c * _decay;
        }
        """;

    /// <summary>The folds: q2 their turn, q3 how many, q4 where the wedge they show starts.</summary>
    public override string CompShader => """
        shader_body
        {
            float2 p = (uv * 2 - 1) * aspect.xy;
            float r = length(p);
            float wedge = M_PI_2 / q3;
            float a = atan2(p.y, p.x) + q2;
            a = abs(a - wedge * floor(a / wedge + 0.5)) + q4;
            float2 from = float2(cos(a), sin(a)) * r * 0.42 + 0.5;
            float3 c = tex2D(sampler_main, from).xyz + GetBlur1(from) * 0.25;
            ret = 1 - exp(-c * c * q1 * 1.7);
        }
        """;

    public override void Start(Random random)
    {
        _hue = random.NextDouble();
        _spin = random.Next(2) == 0 ? -1 : 1;
        _turn = random.NextDouble() * Math.PI;
        _wedges = Wedges[random.Next(Wedges.Length)];
        for (var i = 0; i < _phase.Length; i++)
            _phase[i] = random.NextDouble() * 2 * Math.PI;
    }

    public override void Frame(SceneInput input, MilkValues v)
    {
        var t = input.Time;
        var punch = Math.Min(input.Punch, 2);
        _turn += _spin * input.Seconds * (0.05 + 1.5 * punch);
        _turn %= 2 * Math.PI;

        v.Zoom = 1.006 + 0.022 * punch;
        v.Rot = -_spin * 0.003;
        v.Warp = 0.4;
        v.WarpAnimSpeed = 0.4;
        v.WarpScale = 2;
        v.Decay = 0.95;
        v.MvA = 0;

        v.WaveMode = 6;
        v.WaveY = 0.5;
        v.WaveMystery = -0.25;
        v.WaveScale = 0.35 + 0.3 * punch;
        v.WaveSmoothing = 0.8;
        v.WaveA = Math.Clamp(0.05 + 0.22 * input.KickSoft, 0, 1);
        (v.WaveR, v.WaveG, v.WaveB) = Hsv(_hue + 0.45, 0.6, 1);
        v.WaveBrighten = false;
        v.AdditiveWave = true;

        v.Q[0] = 0.8 + 0.5 * Math.Min(input.KickSoft * SceneInput.Gain(input.Intensity), 1.6);
        v.Q[1] = _turn;
        v.Q[2] = _wedges;
        v.Q[3] = Start(t);
    }

    /// <summary>Where the wedge shown starts, radians clockwise from the right: it sways a little.</summary>
    private static double Start(double t) => 0.12 * Math.Sin(t * 0.05);

    public override void Shapes(SceneInput input, List<MilkShape> shapes)
    {
        var t = input.Time;
        var swell = 0.03 + 0.045 * Math.Min(input.KickSoft * SceneInput.Gain(input.Intensity), 1.6);
        var half = Math.PI / _wedges;
        for (var i = 0; i < Lights; i++)
        {
            // In the wedge that is shown, or just past its edges, each at its own distance out.
            var (r, g, b) = Hsv(_hue + i / (double)Lights * 0.7 + t / 90, 0.75, 1);
            var angle = Start(t) + half * (0.5 + 0.75 * Math.Sin(t * (0.21 + 0.033 * i) + _phase[i * 2]));
            var away = 0.05 + 0.042 * i + 0.03 * Math.Sin(t * (0.17 + 0.027 * i) + _phase[i * 2 + 1]);
            shapes.Add(new MilkShape
            {
                Sides = 32,
                X = 0.5 + away * Math.Cos(angle),
                Y = 0.5 - away * Math.Sin(angle),
                Rad = swell * (0.7 + 0.12 * i),
                R = r, G = g, B = b, A = 0.7,
                R2 = r, G2 = g, B2 = b, A2 = 0,
            });
        }
    }
}

/// <summary>
/// Starfield: stars flying at you out of the dark, a dim cloud of colour behind them.
/// Each kick surges the flight and stretches the stars into streaks, and lifts the cloud.
/// </summary>
public sealed class StarfieldScene : Scene
{
    private const int Stars = 150;
    private const double Nearest = 0.06;

    private readonly double[] _x = new double[Stars];
    private readonly double[] _y = new double[Stars];
    private readonly double[] _z = new double[Stars];
    private readonly double[] _before = new double[Stars];
    private Random _random = new(1);
    private double _hue;

    public StarfieldScene() => Scatter();

    public override string Name => "Starfield";

    /// <summary>
    /// Each point takes the brightest of what lies between it and the middle, q2 of the
    /// way in a frame, so a star is drawn out into a streak; the trails cool to blue.
    /// </summary>
    public override string WarpShader => """
        shader_body
        {
            float2 d = uv - 0.5;
            float3 c = 0;
            [unroll] for (int i = 0; i < 6; i++)
                c = max(c, tex2D(sampler_fc_main, 0.5 + d * (1 - q2 * _frames * i / 5.0)).xyz * (1 - 0.03 * i));
            ret = c * _decay * pow(float3(0.90, 0.96, 1.0), _frames);
        }
        """;

    /// <summary>The stars, a soft halo, and the cloud: q3 its light, q4 to q6 and q7 to q9 its two colours, q10 its drift.</summary>
    public override string CompShader => """
        // Layers of soft noise, each finer than the last and turned, so their grids don't line up.
        float Cloud(float2 p)
        {
            float sum = 0;
            float part = 0.5;
            [unroll] for (int i = 0; i < 5; i++)
            {
                float2 cell = floor(p);
                float2 f = p - cell;
                f = f * f * (3 - 2 * f);
                sum += part * tex2D(sampler_noise_lq, (cell + f + 0.5) / 256.0).x;
                p = float2(p.x * 1.62 + p.y * 1.22, p.y * 1.62 - p.x * 1.22) + 17.3;
                part *= 0.5;
            }
            return sum;
        }
        shader_body
        {
            float2 p = (uv * 2 - 1) * aspect.xy;
            float shape = Cloud(p * 3.1 + float2(q10, 31.4));
            float cloud = pow(saturate(shape * 3.0 - 1.1), 1.5);
            float3 tint = lerp(float3(q4, q5, q6), float3(q7, q8, q9), Cloud(p * 1.7 + float2(71.7, q10)));
            float3 c = tex2D(sampler_main, uv).xyz * 1.5 + GetBlur1(uv) * 0.9;
            ret = 1 - exp(-(c * q1 + tint * cloud * q3));
        }
        """;

    public override void Start(Random random)
    {
        _random = new Random(random.Next());
        _hue = random.NextDouble();
        Scatter();
    }

    private void Scatter()
    {
        for (var i = 0; i < Stars; i++)
        {
            Place(i);
            _before[i] = _z[i] = Nearest + (1 - Nearest) * _random.NextDouble();
        }
    }

    /// <summary>A star anywhere across the far end, but not on the way straight at you.</summary>
    private void Place(int i)
    {
        do
        {
            _x[i] = _random.NextDouble() * 2 - 1;
            _y[i] = _random.NextDouble() * 2 - 1;
        }
        while (_x[i] * _x[i] + _y[i] * _y[i] < 0.02);
        _before[i] = _z[i] = 1;
    }

    public override void Frame(SceneInput input, MilkValues v)
    {
        var punch = Math.Min(input.Punch, 2);
        var speed = 0.10 + 1.1 * punch;
        for (var i = 0; i < Stars; i++)
        {
            _before[i] = _z[i];
            _z[i] -= speed * input.Seconds;
            if (_z[i] < Nearest || Math.Abs(_x[i]) * 0.3 > _z[i] * 0.6 || Math.Abs(_y[i]) * 0.3 > _z[i] * 0.6)
                Place(i);
        }

        v.Zoom = 1;
        v.Warp = 0;
        v.Decay = 0.9;
        v.WaveA = 0;
        v.MvA = 0;

        var lift = Math.Min(input.KickSoft * SceneInput.Gain(input.Intensity), 1.6);
        v.Q[0] = 1 + 0.5 * lift;
        v.Q[1] = 0.002 + 0.05 * punch;
        v.Q[2] = 0.45 + 0.8 * lift;
        SetColour(v, 3, Hsv(_hue, 0.7, 0.8));
        SetColour(v, 6, Hsv(_hue + 0.22, 0.65, 0.9));
        v.Q[9] = input.Time * 0.02;
    }

    public override void Shapes(SceneInput input, List<MilkShape> shapes)
    {
        for (var i = 0; i < Stars; i++)
        {
            var near = 1 - _z[i];
            var alpha = Math.Clamp(near * 1.8, 0, 1);
            if (alpha < 0.02)
                continue;
            shapes.Add(Star(i, alpha));
        }
    }

    /// <summary>A star's radius at a distance: 1 is from the middle to the top edge.</summary>
    private static double Size(double z) => Math.Min(0.003 + 0.0012 / z, 0.014);

    /// <summary>A dot; or, once it moves further in a frame than its own size, the way it came since the last.</summary>
    private MilkShape Star(int i, double alpha)
    {
        // A third of them a little warm, the rest a little cool.
        var warm = i % 3 == 0;
        var (near, far) = (0.3 / _z[i], 0.3 / _before[i]);
        var size = Size(_z[i]);
        var moved = 2 * Math.Sqrt(_x[i] * _x[i] + _y[i] * _y[i]) * (near - far);
        var streak = moved > size;
        return new MilkShape
        {
            Sides = 8,
            X = 0.5 + _x[i] * near, Y = 0.5 + _y[i] * near,
            Streak = streak, FromX = 0.5 + _x[i] * far, FromY = 0.5 + _y[i] * far,
            Rad = streak ? size * 0.5 : size,
            R = 1, G = warm ? 0.93 : 0.96, B = warm ? 0.82 : 1, A = alpha,
            R2 = 1, G2 = warm ? 0.9 : 0.95, B2 = warm ? 0.75 : 1, A2 = streak ? alpha : 0,
            Additive = true,
        };
    }
}

/// <summary>
/// Ink: each kick lets drops of colour fall, which spread, run into each other and curl
/// like ink in water, lit from the side as a liquid. The kick also gives everything
/// already there a push.
/// </summary>
public sealed class InkScene : Scene
{
    private const int MaxDrops = 9;
    private const int DropsABeat = 3;
    private const double DropSeconds = 0.16;

    private readonly double[] _x = new double[MaxDrops];
    private readonly double[] _y = new double[MaxDrops];
    private readonly double[] _size = new double[MaxDrops];
    private readonly double[] _dropHue = new double[MaxDrops];
    private readonly double[] _fell = new double[MaxDrops];
    private Random _random = new(1);
    private double _hue;
    private int _next;

    public InkScene() => Array.Fill(_fell, double.NegativeInfinity);

    public override string Name => "Ink";

    /// <summary>
    /// Ink runs from where it is thick to where it is thin (q2, how fast), curling along
    /// its edges (q3), in a slow current, and mixes a little with what is round it.
    /// </summary>
    public override string WarpShader => """
        shader_body
        {
            float2 e = 0.014 * aspect.zw;
            float2 slope = float2(
                lum(GetBlur3(uv + float2(e.x, 0))) - lum(GetBlur3(uv - float2(e.x, 0))),
                lum(GetBlur3(uv + float2(0, e.y))) - lum(GetBlur3(uv - float2(0, e.y))));
            float2 p = (uv_orig * 2 - 1) * aspect.xy;
            float2 current = float2(
                sin(p.y * 5.1 + time * 0.23) + 0.6 * sin(p.y * 11.3 - time * 0.31 + p.x * 3.0),
                sin(p.x * 4.7 - time * 0.19) + 0.6 * sin(p.x * 10.1 + time * 0.27 - p.y * 4.0));
            float2 from = uv + (slope * q2 + float2(slope.y, -slope.x) * q3 + current * 0.0003) * _frames * aspect.zw;
            float3 c = tex2D(sampler_fc_main, from).xyz;
            ret = lerp(c, GetBlur1(from), saturate(0.025 * _frames * max(1, texsize.y / 540))) * _decay;
        }
        """;

    /// <summary>The ink as a liquid's surface: its thickness makes slopes, lit from the upper left, with a highlight.</summary>
    public override string CompShader => """
        shader_body
        {
            float2 e = 0.006 * aspect.zw;
            float thick = lum(GetBlur1(uv));
            float2 slope = float2(
                lum(GetBlur1(uv + float2(e.x, 0))) - lum(GetBlur1(uv - float2(e.x, 0))),
                lum(GetBlur1(uv + float2(0, e.y))) - lum(GetBlur1(uv - float2(0, e.y))));
            float3 face = normalize(float3(-slope * 9, 1));
            float3 light = normalize(float3(-0.5, -0.6, 0.75));
            float facing = saturate(dot(face, light));
            float shine = pow(saturate(dot(reflect(-light, face), float3(0, 0, 1))), 26);
            float3 c = tex2D(sampler_main, uv).xyz;
            c = c * (0.35 + 0.95 * facing) * q1 + shine * 0.55 * smoothstep(0.03, 0.3, thick);
            ret = 1 - exp(-c * 1.7);
        }
        """;

    public override void Start(Random random)
    {
        _random = new Random(random.Next());
        _hue = random.NextDouble();
        Array.Fill(_fell, double.NegativeInfinity);
    }

    public override void Frame(SceneInput input, MilkValues v)
    {
        if (input.Beat)
        {
            _hue += 0.11;
            var x = 0.18 + 0.64 * _random.NextDouble();
            var y = 0.32 + 0.36 * _random.NextDouble();
            for (var i = 0; i < DropsABeat; i++)
            {
                // One large, the others small and near it.
                var angle = _random.NextDouble() * 2 * Math.PI;
                var away = i == 0 ? 0 : 0.08 + 0.12 * _random.NextDouble();
                _x[_next] = x + away * Math.Cos(angle);
                _y[_next] = y + away * Math.Sin(angle);
                _size[_next] = (i == 0 ? 0.24 : 0.09) * (0.6 + 0.4 * input.Strength);
                _dropHue[_next] = _hue + 0.06 * i;
                _fell[_next] = input.Time - Math.Min(input.SinceBeat, 0.05);
                _next = (_next + 1) % MaxDrops;
            }
        }

        var punch = Math.Min(input.Punch, 2);
        v.Zoom = 1 + 0.008 * punch;
        v.Warp = 0;
        v.Decay = 0.984;
        v.WaveA = 0;
        v.MvA = 0;

        v.Q[0] = 0.85 + 0.6 * Math.Min(input.KickSoft * SceneInput.Gain(input.Intensity), 1.6);
        v.Q[1] = 0.005 + 0.055 * punch;
        v.Q[2] = 0.006 + 0.03 * punch;
    }

    public override void Shapes(SceneInput input, List<MilkShape> shapes)
    {
        for (var i = 0; i < MaxDrops; i++)
        {
            var age = input.Time - _fell[i];
            if (age < 0 || age > DropSeconds)
                continue;
            var p = age / DropSeconds;
            var (r, g, b) = Hsv(_dropHue[i], 0.82, 1);
            // Laid over a little each frame, the same amount a second at any frame rate.
            var alpha = 1 - Math.Pow(1 - 0.32, input.Seconds * WarpGrid.PresetFps);
            shapes.Add(new MilkShape
            {
                Sides = 48, X = _x[i], Y = _y[i], Rad = _size[i] * (0.35 + 0.65 * Math.Sqrt(p)),
                R = r, G = g, B = b, A = Math.Min(1, alpha * 1.3),
                R2 = r, G2 = g, B2 = b, A2 = 0,
            });
        }
    }
}

/// <summary>
/// Ribbons: the left and the right channel, each a line that sheds a sheet of silk, the
/// left's flowing up and the right's down, their colours deepening as they go. Each
/// kick swells the lines and throws the silk further.
/// </summary>
public sealed class RibbonsScene : Scene
{
    private double _hue;

    public override string Name => "Ribbons";

    /// <summary>
    /// The silk flows away from the line across the middle (q2, how fast) in soft folds.
    /// Red fades fastest and blue slowest: the three hold the silk's age, for the composite.
    /// </summary>
    public override string WarpShader => """
        shader_body
        {
            float2 p = (uv_orig * 2 - 1) * aspect.xy;
            float side = p.y / (abs(p.y) + 0.03);
            float fold = sin(p.x * 6.0 + time * 0.6 + p.y * 5.0) + 0.5 * sin(p.x * 13.0 - time * 0.9 - p.y * 9.0);
            float2 from = uv;
            from.y -= side * q2 * (1 + 0.35 * fold) * _frames * aspect.w;
            from.x += 0.0012 * sin(p.y * 14.0 + time * 0.5) * _frames;
            ret = tex2D(sampler_fc_main, from).xyz * pow(float3(0.88, 0.945, 0.974), _frames);
        }
        """;

    /// <summary>
    /// Age to colour: the line itself nearly white, then the ribbon's colour (left's q3 to
    /// q5, right's q6 to q8), then a deeper one (q9 to q11, q12 to q14), with a sheen where
    /// the silk folds.
    /// </summary>
    public override string CompShader => """
        shader_body
        {
            float3 age = lerp(saturate(tex2D(sampler_main, uv).xyz), GetBlur1(uv), 0.65);
            float next = lerp(saturate(tex2D(sampler_main, uv + float2(0, 0.007)).z), GetBlur1(uv + float2(0, 0.007)).z, 0.65);
            float lower = smoothstep(0.44, 0.56, uv.y);
            float3 young = lerp(float3(q3, q4, q5), float3(q6, q7, q8), lower);
            float3 old = lerp(float3(q9, q10, q11), float3(q12, q13, q14), lower);
            float3 c = age.x * 1.1
                     + saturate(age.y - age.x) * young * 1.2
                     + saturate(age.z - age.y) * old * 0.95;
            c *= 1 + clamp((age.z - next) * 3, -0.35, 0.5);
            c += GetBlur2(uv).y * young * 0.25;
            ret = 1 - exp(-c * q1 * 1.3);
        }
        """;

    public override void Start(Random random) => _hue = random.NextDouble();

    public override void Frame(SceneInput input, MilkValues v)
    {
        var t = input.Time;
        var punch = Math.Min(input.Punch, 2);
        var lift = Math.Min(input.KickSoft * SceneInput.Gain(input.Intensity), 1.6);

        v.Zoom = 1;
        v.Warp = 0;
        v.Decay = 0.984;
        v.MvA = 0;

        v.WaveMode = 7;
        v.WaveY = 0.5;
        // Far enough apart, and never so tall, that a line crosses into the other's half:
        // the silk flows apart there, and would smear it.
        v.WaveMystery = 0.50 + 0.04 * Math.Sin(t * 0.19);
        v.WaveScale = 0.45 + 0.24 * punch;
        v.WaveSmoothing = 0.95;
        v.WaveA = Math.Clamp(0.35 + 0.5 * lift, 0, 1);
        v.WaveR = v.WaveG = v.WaveB = 1;
        v.WaveBrighten = false;
        v.AdditiveWave = true;
        v.WaveThick = true;

        var hue = _hue + t / 120;
        v.Q[0] = 0.85 + 0.5 * lift;
        v.Q[1] = 0.0011 + 0.009 * punch;
        SetColour(v, 2, Hsv(hue, 0.65, 1));
        SetColour(v, 5, Hsv(hue + 0.38, 0.65, 1));
        SetColour(v, 8, Hsv(hue + 0.12, 0.85, 0.8));
        SetColour(v, 11, Hsv(hue + 0.50, 0.85, 0.8));
    }
}

/// <summary>
/// Landscape: a wireframe country under a dim horizon, flown over at a steady pace, a
/// flat road between hills. Each kick throws the hills up; they sink back before the next.
/// </summary>
public sealed class LandscapeScene : Scene
{
    private double _hue;
    private double _travel;

    public override string Name => "Landscape";

    /// <summary>
    /// The country is drawn here, over what is left of the last frame: rows of hills from
    /// near to far, each hiding what is behind it. q2 is the hills' height, q3 and q4 how
    /// far along (the part of a row, and whole rows), q5 to q7 the low ground's colour,
    /// q8 to q10 the tops', q11 the horizon's glow.
    /// </summary>
    public override string WarpShader => """
        static const float Eye = 0.42;
        static const float First = 0.6;
        static const float Apart = 0.30;
        static const int Rows = 26;

        float Hill(float x, float row)
        {
            float away = smoothstep(0.35, 1.7, abs(x));
            return away * (0.58 + 0.42 * sin(x * 2.1 + row * 0.9) * cos(x * 0.9 - row * 0.53));
        }

        shader_body
        {
            float2 p = (uv_orig * 2 - 1) * aspect.xy;
            float line_width = 2 * aspect.x / texsize.x * max(1.1, texsize.y / 720);
            float y = p.y + 0.10;
            float3 low = float3(q5, q6, q7);
            float3 high = float3(q8, q9, q10);

            float z0 = First - q3 * Apart;
            float y0 = (Eye - Hill(p.x * z0, q4) * q2) / z0;
            float seen = y0;
            float3 c = lerp(low, high, 0.6) * exp(-abs(y) * 10) * q11 * (y < 0 ? 1 : 0.35);

            [loop] for (int i = 1; i <= Rows; i++)
            {
                float z1 = First + (i - q3) * Apart;
                float y1 = (Eye - Hill(p.x * z1, q4 + i) * q2) / z1;
                if (y1 < seen && y >= y1)
                {
                    if (y < seen)
                    {
                        float s = saturate((y0 - y) / max(y0 - y1, 1e-5));
                        float z = lerp(z0, z1, s);
                        float x = p.x * z;
                        float across = abs(frac(x / 0.45 + 0.5) - 0.5) * 0.45 / z;
                        float along = min(abs(y - y1), abs(y0 - y));
                        float wire = saturate(1.6 - min(across, along) / line_width);
                        float far = saturate(1.05 - (z - First) / (Rows * Apart));
                        float height = saturate(lerp(Hill(x, q4 + i - 1), Hill(x, q4 + i), s) * 1.15);
                        float3 tint = lerp(low, high, height);
                        c = tint * (wire * (0.35 + 0.65 * height) + 0.015 + 0.09 * height) * far * far;
                    }
                    break;
                }
                seen = min(seen, y1);
                y0 = y1;
                z0 = z1;
            }

            ret = max(c, tex2D(sampler_main, uv).xyz * pow(0.55, _frames));
        }
        """;

    /// <summary>The wires and their glow.</summary>
    public override string CompShader => """
        shader_body
        {
            float3 c = tex2D(sampler_main, uv).xyz * 1.2 + GetBlur1(uv) * 0.7 + GetBlur3(uv) * 0.5;
            ret = 1 - exp(-c * q1 * 1.5);
        }
        """;

    public override void Start(Random random)
    {
        _hue = random.NextDouble();
        _travel = random.Next(1000);
    }

    public override void Frame(SceneInput input, MilkValues v)
    {
        var lift = Math.Min(input.KickSoft * SceneInput.Gain(input.Intensity), 1.6);
        _travel += input.Seconds * 1.3;
        if (_travel > 4000)
            _travel -= 4000;
        var row = Math.Floor(_travel);

        v.Zoom = 1;
        v.Warp = 0;
        v.Decay = 0.9;
        v.WaveA = 0;
        v.MvA = 0;

        var hue = _hue + input.Time / 150;
        v.Q[0] = 0.85 + 0.45 * lift;
        v.Q[1] = 0.34 + 0.70 * lift;
        v.Q[2] = _travel - row;
        v.Q[3] = row;
        SetColour(v, 4, Hsv(hue, 0.75, 0.9));
        SetColour(v, 7, Hsv(hue + 0.32, 0.6, 1));
        v.Q[10] = 0.18 + 0.30 * lift;
    }
}

/// <summary>
/// Crystal: outlines nested one in the next, turning against each other. Each kick swells
/// them from the inside out, one after the other, and hurries their turn; their trails
/// split into the colours of the rainbow, as light in cut glass.
/// </summary>
public sealed class CrystalScene : Scene
{
    private const int Layers = 7;
    private const double LayerDelay = 0.028;
    private static readonly int[] Facets = [3, 4, 5, 6];

    private readonly double[] _angle = new double[Layers];
    private double _hue;
    private int _sides = 6;

    public override string Name => "Crystal";

    /// <summary>Red, green and blue each grow away from the middle at their own pace (q2 the spread).</summary>
    public override string WarpShader => """
        shader_body
        {
            float2 d = (uv - 0.5) * q2 * _frames;
            ret.x = tex2D(sampler_fc_main, uv - d).x;
            ret.y = tex2D(sampler_fc_main, uv).y;
            ret.z = tex2D(sampler_fc_main, uv + d).z;
            ret *= _decay;
        }
        """;

    /// <summary>The outlines, their glow, and a faint sparkle of facets (q3 the sides, q4 their turn).</summary>
    public override string CompShader => """
        shader_body
        {
            float2 p = (uv * 2 - 1) * aspect.xy;
            float facet = floor((atan2(p.y, p.x) + q4) / (M_PI_2 / (q3 * 2)));
            float shade = 0.8 + 0.2 * sin(facet * 2.4 + time * 0.5);
            float3 c = tex2D(sampler_main, uv).xyz * 1.2 + GetBlur1(uv) * 0.4 + GetBlur3(uv) * 0.35;
            ret = 1 - exp(-c * shade * q1 * 1.3);
        }
        """;

    public override void Start(Random random)
    {
        _hue = random.NextDouble();
        _sides = Facets[random.Next(Facets.Length)];
        for (var i = 0; i < Layers; i++)
            _angle[i] = random.NextDouble() * 2 * Math.PI;
    }

    /// <summary>The kick as layer <paramref name="layer"/> feels it: a little later further out, rising over 30 ms.</summary>
    private static double Swell(SceneInput input, int layer)
    {
        var since = input.SinceBeat - layer * LayerDelay;
        if (since < 0 || since > 2)
            return 0;
        var rise = Math.Min(1, since / 0.03);
        return Math.Min(rise * Math.Exp(-since / BeatDetector.KickSeconds) * (0.5 + 0.5 * input.Strength) * SceneInput.Gain(input.Intensity), 1.6);
    }

    public override void Frame(SceneInput input, MilkValues v)
    {
        var punch = Math.Min(input.Punch, 2);
        for (var i = 0; i < Layers; i++)
        {
            var way = i % 2 == 0 ? 1 : -1;
            _angle[i] = (_angle[i] + way * input.Seconds * (0.10 + 0.03 * i + 1.3 * punch)) % (2 * Math.PI);
        }

        v.Zoom = 1.004 + 0.016 * punch;
        v.Rot = 0.001;
        v.Warp = 0;
        v.Decay = 0.915;
        v.WaveA = 0;
        v.MvA = 0;

        v.Q[0] = 0.8 + 0.45 * Math.Min(input.KickSoft * SceneInput.Gain(input.Intensity), 1.6);
        v.Q[1] = 0.003 + 0.010 * punch;
        v.Q[2] = _sides;
        v.Q[3] = _angle[0];
    }

    public override void Shapes(SceneInput input, List<MilkShape> shapes)
    {
        // From the outside in, so the inner faces lie over the outer.
        for (var i = Layers - 1; i >= 0; i--)
        {
            var swell = Swell(input, i);
            var (r, g, b) = Hsv(_hue + 0.06 * i + input.Time / 80, 0.72, 1);
            shapes.Add(new MilkShape
            {
                Sides = _sides, X = 0.5, Y = 0.5,
                Rad = (0.09 + 0.115 * i) * (1 + 0.22 * swell), Ang = _angle[i],
                R = r * 0.1, G = g * 0.1, B = b * 0.1, A = 0.10,
                R2 = r * 0.35, G2 = g * 0.35, B2 = b * 0.35, A2 = 0.10,
                BorderR = r, BorderG = g, BorderB = b, BorderA = Math.Min(1, 0.55 + 0.4 * swell),
                Thick = true,
            });
        }
    }
}
