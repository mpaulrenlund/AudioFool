namespace AudioFool.Core.Visualizer;

/// <summary>
/// A custom shape, in MilkDrop's terms (its shapecode_ variables): a regular
/// polygon with a colour at the centre fading to another at the edge, and an
/// optional border. Many sides make a circle.
/// </summary>
public struct MilkShape
{
    /// <summary>sides: 3 to 100.</summary>
    public int Sides;

    /// <summary>x, y: the centre, 0 to 1, (0.5, 0.5) the middle, y 1 the top.</summary>
    public double X, Y;

    /// <summary>rad: the radius, 1 the distance from the middle to the top edge; ang: its turn, radians.</summary>
    public double Rad, Ang;

    /// <summary>r, g, b, a: the colour at the centre; r2, g2, b2, a2 at the edge.</summary>
    public double R, G, B, A, R2, G2, B2, A2;

    /// <summary>border_r, border_g, border_b, border_a: the border's colour; a 0 draws none.</summary>
    public double BorderR, BorderG, BorderB, BorderA;

    /// <summary>additive: light added rather than laid over; thick: a border twice as wide.</summary>
    public bool Additive, Thick;

    /// <summary>
    /// AudioFool's own, not MilkDrop's: a line instead of a polygon, from FromX, FromY
    /// (the second colour) to X, Y (the first), rad half its width. For what moves
    /// further in a frame than its own size, which as dots would leave gaps.
    /// </summary>
    public bool Streak;
    public double FromX, FromY;
}

/// <summary>
/// What is drawn into the picture each frame after the warp, as triangles for the
/// GPU: the main wave (MilkDrop's wave modes), custom shapes, the borders and the
/// centre's darkening. Two lists, laid over (alpha) and added (additive), each
/// vertex <see cref="Floats"/> floats: x, y in clip space (-1 to 1, y up), r, g, b,
/// a, and the line's across-coordinate and half width in pixels, so the shader can
/// soften its edges. Positions come in MilkDrop's 0 to 1 (y up). Nothing is
/// allocated per frame.
/// </summary>
public sealed class MilkGeometry
{
    public const int Floats = 8;

    /// <summary>A wave's line, half its width in pixels at 1080 lines (thick: twice).</summary>
    private const double LineHalfWidth = 1.0;

    private readonly float[] _smooth = new float[SceneInput.WaveSamples];
    private readonly float[] _px = new float[SceneInput.WaveSamples + 1];
    private readonly float[] _py = new float[SceneInput.WaveSamples + 1];

    public MilkGeometry(int capacity = 48 * 1024)
    {
        Blend = new float[capacity * Floats];
        Additive = new float[capacity * Floats];
        SetSize(1, 1);
    }

    /// <summary>Triangles laid over what is there, and their vertex count.</summary>
    public float[] Blend { get; }
    public int BlendCount { get; private set; }

    /// <summary>Triangles that add their light, and their vertex count.</summary>
    public float[] Additive { get; }
    public int AdditiveCount { get; private set; }

    public int Width { get; private set; } = 1;
    public int Height { get; private set; } = 1;

    public void SetSize(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
    }

    public void Clear()
    {
        BlendCount = 0;
        AdditiveCount = 0;
    }

    /// <summary>Pixels per 1080 lines: lines keep their look at any size.</summary>
    private double Scale => Math.Max(1, Height / 1080.0);

    /// <summary>x shrunk on a wide picture (y on a tall one), so circles stay round.</summary>
    private double AspectX => Width > Height ? Height / (double)Width : 1;
    private double AspectY => Height > Width ? Width / (double)Height : 1;

    // ------------------------------------------------------------ the main wave

    /// <summary>
    /// The main wave for <paramref name="values"/>, from the input's waveform,
    /// <paramref name="weight"/> of its opacity (less while a scene fades out).
    /// MilkDrop's modes 0 (a ring round wave_x, wave_y; wave_mystery grows or shrinks
    /// it), 6 (a line across at wave_y, tilted by wave_mystery) and 7 (two lines, left
    /// and right, wave_mystery apart); any other mode draws as 6 for now.
    /// </summary>
    public void Wave(MilkValues values, SceneInput input, double time, double weight)
    {
        var alpha = Math.Clamp(values.WaveA, 0, 1) * Math.Clamp(weight, 0, 1);
        if (alpha < 0.002)
            return;

        var (r, g, b) = (values.WaveR, values.WaveG, values.WaveB);
        if (values.WaveBrighten)
        {
            var max = Math.Max(r, Math.Max(g, b));
            if (max > 0.0001)
                (r, g, b) = (r / max, g / max, b / max);
        }

        var half = LineHalfWidth * Scale * (values.WaveThick ? 2 : 1);
        var additive = values.AdditiveWave;
        var centreX = values.WaveX * 2 - 1;
        var centreY = values.WaveY * 2 - 1;
        var scale = values.WaveScale;

        switch (values.WaveMode)
        {
            case 0:
            {
                // A ring of 288 points; the last tenth blends into the start so it joins.
                const int n = SceneInput.WaveSamples / 2;
                const int offset = (SceneInput.WaveSamples - n) / 2;
                Smooth(input.WaveLeft, input.WaveRight, values.WaveSmoothing);
                for (var i = 0; i < n; i++)
                {
                    var radius = 0.5 + 0.4 * _smooth[i + offset] * scale + values.WaveMystery;
                    if (i < n / 10)
                    {
                        var mix = i / (n * 0.1);
                        mix = 0.5 - 0.5 * Math.Cos(mix * Math.PI);
                        var other = 0.5 + 0.4 * _smooth[(i + n + offset) % SceneInput.WaveSamples] * scale + values.WaveMystery;
                        radius = other * (1 - mix) + radius * mix;
                    }
                    var angle = i / (double)(n - 1) * 2 * Math.PI + time * 0.2;
                    _px[i] = (float)(radius * Math.Cos(angle) * AspectX + centreX);
                    _py[i] = (float)(radius * Math.Sin(angle) * AspectY + centreY);
                }
                _px[n] = _px[0];
                _py[n] = _py[0];
                Points(n + 1, values.WaveDots, r, g, b, alpha, half, additive);
                break;
            }
            case 7:
            {
                var gap = Math.Clamp(values.WaveMystery, -1, 1) * 0.5;
                Across(input.WaveLeft, centreY + gap, 0, scale, values.WaveSmoothing);
                Points(SceneInput.WaveSamples / 2, values.WaveDots, r, g, b, alpha, half, additive);
                Across(input.WaveRight, centreY - gap, 0, scale, values.WaveSmoothing);
                Points(SceneInput.WaveSamples / 2, values.WaveDots, r, g, b, alpha, half, additive);
                break;
            }
            default:
            {
                Smooth(input.WaveLeft, input.WaveRight, values.WaveSmoothing);
                Across(_smooth, centreY, Math.Clamp(values.WaveMystery, -1, 1) * Math.PI / 4, scale, smoothing: -1);
                Points(SceneInput.WaveSamples / 2, values.WaveDots, r, g, b, alpha, half, additive);
                break;
            }
        }
    }

    /// <summary>Into _smooth: the two channels' average, smoothed both ways.</summary>
    private void Smooth(float[] left, float[] right, double smoothing)
    {
        for (var i = 0; i < _smooth.Length; i++)
            _smooth[i] = (left[i] + right[i]) * 0.5f;
        SmoothInPlace(_smooth, smoothing);
    }

    private static void SmoothInPlace(float[] samples, double smoothing)
    {
        var k = (float)(Math.Clamp(smoothing, 0, 0.95) * 0.75);
        for (var i = 1; i < samples.Length; i++)
            samples[i] = samples[i] * (1 - k) + samples[i - 1] * k;
        for (var i = samples.Length - 2; i >= 0; i--)
            samples[i] = samples[i] * (1 - k) + samples[i + 1] * k;
    }

    /// <summary>A line across the picture at <paramref name="y"/>, tilted by <paramref name="tilt"/>, from every other sample.</summary>
    private void Across(float[] samples, double y, double tilt, double scale, double smoothing)
    {
        if (smoothing >= 0 && !ReferenceEquals(samples, _smooth))
        {
            Array.Copy(samples, _smooth, _smooth.Length);
            SmoothInPlace(_smooth, smoothing);
            samples = _smooth;
        }

        var n = SceneInput.WaveSamples / 2;
        var cos = Math.Cos(tilt);
        var sin = Math.Sin(tilt);
        for (var i = 0; i < n; i++)
        {
            var along = (i / (double)(n - 1) * 2 - 1) * 1.05;
            var off = samples[i * 2] * scale * 0.5;
            _px[i] = (float)(along * cos - off * sin);
            _py[i] = (float)(along * sin + off * cos + y);
        }
    }

    private void Points(int count, bool dots, double r, double g, double b, double a, double half, bool additive)
    {
        if (dots)
        {
            for (var i = 0; i < count; i++)
                Dot(_px[i], _py[i], half * 1.5, r, g, b, a, additive);
            return;
        }

        for (var i = 0; i + 1 < count; i++)
            Segment(_px[i], _py[i], _px[i + 1], _py[i + 1], half, r, g, b, a, r, g, b, a, additive);
    }

    // ------------------------------------------------------------ shapes and borders

    /// <summary>A custom shape, <paramref name="weight"/> of its opacity.</summary>
    public void Shape(in MilkShape shape, double weight)
    {
        var sides = Math.Clamp(shape.Sides, 3, 100);
        var w = Math.Clamp(weight, 0, 1);
        var cx = shape.X * 2 - 1;
        var cy = shape.Y * 2 - 1;
        var a = Math.Clamp(shape.A, 0, 1) * w;
        var a2 = Math.Clamp(shape.A2, 0, 1) * w;

        if (shape.Streak)
        {
            Segment(shape.FromX * 2 - 1, shape.FromY * 2 - 1, cx, cy, Math.Max(0.5, shape.Rad * Math.Min(Width, Height) / 2),
                shape.R2, shape.G2, shape.B2, a2, shape.R, shape.G, shape.B, a, shape.Additive);
            return;
        }

        if (a > 0.002 || a2 > 0.002)
        {
            for (var i = 0; i < sides; i++)
            {
                var (x0, y0) = Corner(shape, cx, cy, i, sides);
                var (x1, y1) = Corner(shape, cx, cy, i + 1, sides);
                Vertex(shape.Additive, cx, cy, shape.R, shape.G, shape.B, a, 0, 1);
                Vertex(shape.Additive, x0, y0, shape.R2, shape.G2, shape.B2, a2, 0, 1);
                Vertex(shape.Additive, x1, y1, shape.R2, shape.G2, shape.B2, a2, 0, 1);
            }
        }

        var border = Math.Clamp(shape.BorderA, 0, 1) * w;
        if (border > 0.002)
        {
            var half = LineHalfWidth * Scale * (shape.Thick ? 2 : 1);
            for (var i = 0; i < sides; i++)
            {
                var (x0, y0) = Corner(shape, cx, cy, i, sides);
                var (x1, y1) = Corner(shape, cx, cy, i + 1, sides);
                Segment(x0, y0, x1, y1, half, shape.BorderR, shape.BorderG, shape.BorderB, border,
                    shape.BorderR, shape.BorderG, shape.BorderB, border, shape.Additive);
            }
        }
    }

    private (double X, double Y) Corner(in MilkShape shape, double cx, double cy, int i, int sides)
    {
        var angle = shape.Ang + i * 2 * Math.PI / sides + Math.PI / 4;
        return (cx + shape.Rad * Math.Cos(angle) * AspectX, cy + shape.Rad * Math.Sin(angle) * AspectY);
    }

    /// <summary>The outer and inner borders (ob_ and ib_), <paramref name="weight"/> of their opacity.</summary>
    public void Borders(MilkValues values, double weight)
    {
        var w = Math.Clamp(weight, 0, 1);
        var outer = Math.Clamp(values.ObSize, 0, 0.5) * 2;
        var inner = Math.Clamp(values.IbSize, 0, 0.5) * 2;
        Frame(1, outer, values.ObR, values.ObG, values.ObB, Math.Clamp(values.ObA, 0, 1) * w);
        Frame(1 - outer, inner, values.IbR, values.IbG, values.IbB, Math.Clamp(values.IbA, 0, 1) * w);
    }

    /// <summary>A rectangular frame whose outside is <paramref name="edge"/> from the middle, <paramref name="thickness"/> deep.</summary>
    private void Frame(double edge, double thickness, double r, double g, double b, double a)
    {
        if (a < 0.002 || thickness <= 0)
            return;
        var inside = edge - thickness;
        Rect(-edge, inside, edge, edge, r, g, b, a);       // top
        Rect(-edge, -edge, edge, -inside, r, g, b, a);     // bottom
        Rect(-edge, -inside, -inside, inside, r, g, b, a); // left
        Rect(inside, -inside, edge, inside, r, g, b, a);   // right
    }

    private void Rect(double x0, double y0, double x1, double y1, double r, double g, double b, double a)
    {
        Vertex(false, x0, y0, r, g, b, a, 0, 1);
        Vertex(false, x0, y1, r, g, b, a, 0, 1);
        Vertex(false, x1, y1, r, g, b, a, 0, 1);
        Vertex(false, x0, y0, r, g, b, a, 0, 1);
        Vertex(false, x1, y1, r, g, b, a, 0, 1);
        Vertex(false, x1, y0, r, g, b, a, 0, 1);
    }

    /// <summary>
    /// darken_center: a soft dark spot over the middle each frame, which keeps a
    /// zooming picture's centre from burning out.
    /// </summary>
    public void DarkenCenter(double weight)
    {
        const int sides = 24;
        var a = 3.0 / 32 * Math.Clamp(weight, 0, 1);
        var radius = 0.15;
        for (var i = 0; i < sides; i++)
        {
            var a0 = i * 2 * Math.PI / sides;
            var a1 = (i + 1) * 2 * Math.PI / sides;
            Vertex(false, 0, 0, 0, 0, 0, a, 0, 1);
            Vertex(false, radius * Math.Cos(a0) * AspectX, radius * Math.Sin(a0) * AspectY, 0, 0, 0, 0, 0, 1);
            Vertex(false, radius * Math.Cos(a1) * AspectX, radius * Math.Sin(a1) * AspectY, 0, 0, 0, 0, 0, 1);
        }
    }

    // ------------------------------------------------------------ triangles

    /// <summary>A line from one point to the next, half <paramref name="half"/> pixels wide, its edges softened.</summary>
    private void Segment(double x0, double y0, double x1, double y1, double half,
        double r0, double g0, double b0, double a0, double r1, double g1, double b1, double a1, bool additive)
    {
        // The perpendicular, worked out in pixels so the width is even whichever way it runs.
        var dx = (x1 - x0) * Width / 2;
        var dy = (y1 - y0) * Height / 2;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-6)
            return;
        var reach = half + 0.5;
        var nx = -dy / length * reach * 2 / Width;
        var ny = dx / length * reach * 2 / Height;
        var w = (float)reach;

        Vertex(additive, x0 - nx, y0 - ny, r0, g0, b0, a0, -1, w);
        Vertex(additive, x0 + nx, y0 + ny, r0, g0, b0, a0, 1, w);
        Vertex(additive, x1 + nx, y1 + ny, r1, g1, b1, a1, 1, w);
        Vertex(additive, x0 - nx, y0 - ny, r0, g0, b0, a0, -1, w);
        Vertex(additive, x1 + nx, y1 + ny, r1, g1, b1, a1, 1, w);
        Vertex(additive, x1 - nx, y1 - ny, r1, g1, b1, a1, -1, w);
    }

    private void Dot(double x, double y, double half, double r, double g, double b, double a, bool additive)
    {
        var hx = half * 2 / Width;
        var hy = half * 2 / Height;
        Vertex(additive, x - hx, y - hy, r, g, b, a, 0, 1);
        Vertex(additive, x - hx, y + hy, r, g, b, a, 0, 1);
        Vertex(additive, x + hx, y + hy, r, g, b, a, 0, 1);
        Vertex(additive, x - hx, y - hy, r, g, b, a, 0, 1);
        Vertex(additive, x + hx, y + hy, r, g, b, a, 0, 1);
        Vertex(additive, x + hx, y - hy, r, g, b, a, 0, 1);
    }

    private void Vertex(bool additive, double x, double y, double r, double g, double b, double a, float across, float half)
    {
        var list = additive ? Additive : Blend;
        var count = additive ? AdditiveCount : BlendCount;
        if ((count + 1) * Floats > list.Length)
            return;

        var i = count * Floats;
        list[i] = (float)x;
        list[i + 1] = (float)y;
        list[i + 2] = (float)r;
        list[i + 3] = (float)g;
        list[i + 4] = (float)b;
        list[i + 5] = (float)a;
        list[i + 6] = across;
        list[i + 7] = half;
        if (additive)
            AdditiveCount++;
        else
            BlendCount++;
    }
}
