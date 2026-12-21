namespace AudioFool.Core.Visualizer;

/// <summary>
/// One frame's settings for the visualizer, in MilkDrop 2's own terms: each field is
/// the per-frame variable of the same name in a MilkDrop preset (zoom, rot, warp,
/// decay, wave_r, ob_size, q1...), and <see cref="Reset"/> gives MilkDrop's own
/// defaults (CState::Default in its source). A scene sets them every frame as a
/// preset's per-frame equations do, so a preset reader could fill them the same way.
/// <para>
/// Fields rather than properties: a frame sets dozens of them, and they are plain
/// numbers with nothing to check. Motion values are per frame at 60 frames a second,
/// as presets were made; <see cref="WarpGrid"/> scales them to the real frame rate.
/// </para>
/// </summary>
public sealed class MilkValues
{
    // ---- Motion: the warp mesh (MilkDrop's zoom, zoomexp, rot, warp, cx, cy, dx, dy, sx, sy)

    /// <summary>zoom: above 1 the picture grows from the centre each frame, below 1 it shrinks.</summary>
    public double Zoom;

    /// <summary>zoomexp: how much more the edges zoom than the middle.</summary>
    public double ZoomExp;

    /// <summary>rot: radians turned each frame; the sign sets which way.</summary>
    public double Rot;

    /// <summary>warp: how far the picture wobbles; warpanimspeed and warpscale set its speed and size.</summary>
    public double Warp, WarpAnimSpeed, WarpScale;

    /// <summary>cx, cy: the centre of zoom, rotation and stretch, 0 to 1 (0.5 the middle).</summary>
    public double Cx, Cy;

    /// <summary>dx, dy: the picture's drift each frame.</summary>
    public double Dx, Dy;

    /// <summary>sx, sy: stretch each frame.</summary>
    public double Sx, Sy;

    // ---- Trails

    /// <summary>decay: how much of the last frame stays, 1 none fading, 0.95 a heavy fade.</summary>
    public double Decay;

    // ---- The composite (MilkDrop's picture drawn to the screen without a comp shader)

    /// <summary>gamma: brightness, 1 as is, 2 twice as bright (up to 8).</summary>
    public double Gamma;

    /// <summary>echo_zoom, echo_alpha, echo_orient: a zoomed, flipped copy laid over the picture.</summary>
    public double EchoZoom, EchoAlpha;
    public int EchoOrient;

    /// <summary>brighten, darken, solarize, invert: MilkDrop's four filters, in that order.</summary>
    public bool Brighten, Darken, Solarize, Invert;

    /// <summary>darken_center: dims the middle a little each frame, so it doesn't burn out.</summary>
    public bool DarkenCenter;

    /// <summary>wrap: whether the picture wraps round at the edges as it moves.</summary>
    public bool Wrap;

    // ---- The main wave

    /// <summary>wave_mode: its shape (see <see cref="MilkGeometry.Wave"/>).</summary>
    public int WaveMode;

    /// <summary>wave_a, wave_r, wave_g, wave_b: its opacity and colour.</summary>
    public double WaveA, WaveR, WaveG, WaveB;

    /// <summary>wave_x, wave_y: where it sits, 0 to 1, (0.5, 0.5) the middle; y 1 the top.</summary>
    public double WaveX, WaveY;

    /// <summary>wave_scale, wave_smoothing, wave_mystery: its size, how smooth, and a mode's own setting.</summary>
    public double WaveScale, WaveSmoothing, WaveMystery;

    /// <summary>additivewave, wave_dots, wave_thick, wave_brighten: added light, dots, double width, full colour.</summary>
    public bool AdditiveWave, WaveDots, WaveThick, WaveBrighten;

    // ---- Borders

    /// <summary>ob_size and colour: the outer border, drawn into the picture each frame.</summary>
    public double ObSize, ObR, ObG, ObB, ObA;

    /// <summary>ib_size and colour: the inner border, just inside it.</summary>
    public double IbSize, IbR, IbG, IbB, IbA;

    // ---- Motion vectors (kept for presets; not drawn yet)

    public double MvX, MvY, MvDx, MvDy, MvL, MvR, MvG, MvB, MvA;

    // ---- What the shaders see

    /// <summary>b1n..b3x, b1ed: the blur levels' ranges and edge darkening.</summary>
    public double B1n, B1x, B2n, B2x, B3n, B3x, B1ed;

    /// <summary>q1 to q32 (index 0 to 31): what per-frame code hands its shaders.</summary>
    public readonly double[] Q = new double[32];

    public MilkValues() => Reset();

    /// <summary>MilkDrop 2's defaults (CState::Default).</summary>
    public void Reset()
    {
        Zoom = 1; ZoomExp = 1; Rot = 0; Warp = 1; WarpAnimSpeed = 1; WarpScale = 1;
        Cx = 0.5; Cy = 0.5; Dx = 0; Dy = 0; Sx = 1; Sy = 1;
        Decay = 0.98;
        Gamma = 2; EchoZoom = 2; EchoAlpha = 0; EchoOrient = 0;
        Brighten = Darken = Solarize = Invert = DarkenCenter = false;
        Wrap = true;
        WaveMode = 0; WaveA = 0.8; WaveR = WaveG = WaveB = 1; WaveX = 0.5; WaveY = 0.5;
        WaveScale = 1; WaveSmoothing = 0.75; WaveMystery = 0;
        AdditiveWave = WaveDots = WaveThick = false;
        WaveBrighten = true;
        ObSize = 0.01; ObR = ObG = ObB = 0; ObA = 0;
        IbSize = 0.01; IbR = IbG = IbB = 0.25; IbA = 0;
        MvX = 12; MvY = 9; MvDx = 0; MvDy = 0; MvL = 0.9; MvR = MvG = MvB = 1; MvA = 1;
        B1n = B2n = B3n = 0; B1x = B2x = B3x = 1; B1ed = 0.25;
        Array.Clear(Q);
    }

    public void CopyFrom(MilkValues other) => Blend(other, other, 1);

    /// <summary>
    /// This frame's values part way from <paramref name="from"/> to <paramref name="to"/>
    /// (<paramref name="t"/> 0 to 1), for a change of scene: numbers in between, the
    /// rest (modes, switches) taking the new scene's from halfway.
    /// </summary>
    public void Blend(MilkValues from, MilkValues to, double t)
    {
        t = Math.Clamp(t, 0, 1);
        var late = t >= 0.5 ? to : from;
        double L(double a, double b) => a + (b - a) * t;

        Zoom = L(from.Zoom, to.Zoom); ZoomExp = L(from.ZoomExp, to.ZoomExp); Rot = L(from.Rot, to.Rot);
        Warp = L(from.Warp, to.Warp); WarpAnimSpeed = L(from.WarpAnimSpeed, to.WarpAnimSpeed); WarpScale = L(from.WarpScale, to.WarpScale);
        Cx = L(from.Cx, to.Cx); Cy = L(from.Cy, to.Cy); Dx = L(from.Dx, to.Dx); Dy = L(from.Dy, to.Dy);
        Sx = L(from.Sx, to.Sx); Sy = L(from.Sy, to.Sy);
        Decay = L(from.Decay, to.Decay);
        Gamma = L(from.Gamma, to.Gamma); EchoZoom = L(from.EchoZoom, to.EchoZoom); EchoAlpha = L(from.EchoAlpha, to.EchoAlpha);
        EchoOrient = late.EchoOrient;
        Brighten = late.Brighten; Darken = late.Darken; Solarize = late.Solarize; Invert = late.Invert;
        DarkenCenter = late.DarkenCenter; Wrap = late.Wrap;
        WaveMode = late.WaveMode;
        WaveA = L(from.WaveA, to.WaveA); WaveR = L(from.WaveR, to.WaveR); WaveG = L(from.WaveG, to.WaveG); WaveB = L(from.WaveB, to.WaveB);
        WaveX = L(from.WaveX, to.WaveX); WaveY = L(from.WaveY, to.WaveY);
        WaveScale = L(from.WaveScale, to.WaveScale); WaveSmoothing = L(from.WaveSmoothing, to.WaveSmoothing); WaveMystery = L(from.WaveMystery, to.WaveMystery);
        AdditiveWave = late.AdditiveWave; WaveDots = late.WaveDots; WaveThick = late.WaveThick; WaveBrighten = late.WaveBrighten;
        ObSize = L(from.ObSize, to.ObSize); ObR = L(from.ObR, to.ObR); ObG = L(from.ObG, to.ObG); ObB = L(from.ObB, to.ObB); ObA = L(from.ObA, to.ObA);
        IbSize = L(from.IbSize, to.IbSize); IbR = L(from.IbR, to.IbR); IbG = L(from.IbG, to.IbG); IbB = L(from.IbB, to.IbB); IbA = L(from.IbA, to.IbA);
        MvX = L(from.MvX, to.MvX); MvY = L(from.MvY, to.MvY); MvDx = L(from.MvDx, to.MvDx); MvDy = L(from.MvDy, to.MvDy);
        MvL = L(from.MvL, to.MvL); MvR = L(from.MvR, to.MvR); MvG = L(from.MvG, to.MvG); MvB = L(from.MvB, to.MvB); MvA = L(from.MvA, to.MvA);
        B1n = L(from.B1n, to.B1n); B1x = L(from.B1x, to.B1x); B2n = L(from.B2n, to.B2n); B2x = L(from.B2x, to.B2x);
        B3n = L(from.B3n, to.B3n); B3x = L(from.B3x, to.B3x); B1ed = L(from.B1ed, to.B1ed);
        for (var i = 0; i < Q.Length; i++)
            Q[i] = L(from.Q[i], to.Q[i]);
    }
}
