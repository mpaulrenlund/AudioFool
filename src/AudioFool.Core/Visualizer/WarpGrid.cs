namespace AudioFool.Core.Visualizer;

/// <summary>What a point of the grid is, as MilkDrop's per-vertex ("per-pixel") equations see it.</summary>
/// <param name="X">x, 0 at the left to 1 at the right (a little less across on a tall picture).</param>
/// <param name="Y">y, 0 at the top to 1 at the bottom (a little less down on a wide picture).</param>
/// <param name="Rad">rad: the distance from the centre, 1 at the middle of the left and right edges on a wide picture.</param>
/// <param name="Ang">ang: the angle, 0 to the right, anticlockwise, -pi to pi.</param>
public readonly record struct VertexPoint(double X, double Y, double Rad, double Ang);

/// <summary>A point's motion, starting from the frame's own values: what per-vertex equations may change.</summary>
public struct VertexMotion
{
    public double Zoom, ZoomExp, Rot, Warp, Cx, Cy, Dx, Dy, Sx, Sy;
}

/// <summary>MilkDrop's per-vertex equations: change <paramref name="m"/> for the point <paramref name="p"/>.</summary>
public interface IVertexMotion
{
    void Move(ref VertexMotion m, in VertexPoint p);
}

/// <summary>
/// MilkDrop's warp mesh: a grid of points over the picture, each told where in the
/// last frame to take its colour from. Drawn with those coordinates, the last
/// frame comes back zoomed, turned, wobbled and moved, which is what makes
/// MilkDrop's trails, tunnels and smoke.
/// <para>
/// The grid and the arithmetic are MilkDrop 2's (plugin.cpp builds the grid,
/// milkdropfs.cpp's ComputeGridAlphaValues the coordinates), with two changes for
/// Direct3D 11 and any frame rate: no half-texel offset, and the motion values,
/// made for 60 frames a second, scaled to the real time between frames (zoom and
/// stretch as powers, the rest in proportion), so a second looks the same at 60 or
/// 144 Hz.
/// </para>
/// <para>
/// <see cref="X"/>/<see cref="Y"/> are the points in clip space (-1 to 1, y up),
/// <see cref="U"/>/<see cref="V"/> where each reads the last frame (0 to 1, v
/// down), <see cref="UOrig"/>/<see cref="VOrig"/> where it sits in it, and
/// <see cref="Rad"/>/<see cref="Ang"/> as above: what MilkDrop 2's warp shaders get.
/// </para>
/// </summary>
public sealed class WarpGrid
{
    public const int DefaultColumns = 48;
    public const int DefaultRows = 36;

    /// <summary>The frame rate MilkDrop's motion values are made for.</summary>
    public const double PresetFps = 60;

    public WarpGrid(int columns = DefaultColumns, int rows = DefaultRows)
    {
        if (columns < 2 || rows < 2) throw new ArgumentOutOfRangeException(nameof(columns));

        Columns = columns;
        Rows = rows;
        var n = (columns + 1) * (rows + 1);
        X = new float[n];
        Y = new float[n];
        Rad = new float[n];
        Ang = new float[n];
        U = new float[n];
        V = new float[n];
        UOrig = new float[n];
        VOrig = new float[n];

        var i = 0;
        for (var y = 0; y <= rows; y++)
            for (var x = 0; x <= columns; x++, i++)
            {
                X[i] = x / (float)columns * 2 - 1;
                Y[i] = y / (float)rows * 2 - 1;
                UOrig[i] = X[i] * 0.5f + 0.5f;
                VOrig[i] = -Y[i] * 0.5f + 0.5f;
            }

        SetSize(1, 1);
    }

    public int Columns { get; }
    public int Rows { get; }
    public int VertexCount => X.Length;

    public float[] X { get; }
    public float[] Y { get; }
    public float[] Rad { get; }
    public float[] Ang { get; }
    public float[] U { get; }
    public float[] V { get; }
    public float[] UOrig { get; }
    public float[] VOrig { get; }

    /// <summary>MilkDrop's m_fAspectX and m_fAspectY: 1 along the longer side, under 1 along the shorter.</summary>
    public double AspectX { get; private set; }
    public double AspectY { get; private set; }

    /// <summary>The picture's size in pixels, for its shape: sets the aspect, rad and ang.</summary>
    public void SetSize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        AspectX = height > width ? width / (double)height : 1;
        AspectY = width > height ? height / (double)width : 1;

        var centreX = Columns / 2;
        var centreY = Rows / 2;
        var i = 0;
        for (var y = 0; y <= Rows; y++)
            for (var x = 0; x <= Columns; x++, i++)
            {
                var ax = X[i] * AspectX;
                var ay = Y[i] * AspectY;
                Rad[i] = (float)Math.Sqrt(ax * ax + ay * ay);
                Ang[i] = x == centreX && y == centreY ? 0 : (float)Math.Atan2(ay, ax);
            }
    }

    /// <summary>
    /// Works out where every point reads the last frame: the frame's
    /// <paramref name="values"/>, each point's own if <paramref name="motion"/> moves
    /// them, <paramref name="time"/> seconds since the start (the wobble's clock) and
    /// <paramref name="seconds"/> since the last frame.
    /// </summary>
    public void Compute(MilkValues values, double time, double seconds, IVertexMotion? motion) =>
        Fill(values, time, seconds, motion, U, V, blendWeight: -1);

    /// <summary>
    /// During a change of scene, the leaving scene's coordinates mixed into those
    /// <see cref="Compute"/> just made: <paramref name="newWeight"/> of the new, the
    /// rest of the old, point by point, as MilkDrop blends two presets.
    /// </summary>
    public void BlendWith(MilkValues values, double time, double seconds, IVertexMotion? motion, double newWeight) =>
        Fill(values, time, seconds, motion, U, V, Math.Clamp(newWeight, 0, 1));

    private void Fill(MilkValues values, double time, double seconds, IVertexMotion? motion, float[] us, float[] vs, double blendWeight)
    {
        var frames = Math.Clamp(seconds, 0, 0.25) * PresetFps;
        var warpTime = time * values.WarpAnimSpeed;
        var warpScaleInv = 1.0 / (values.WarpScale == 0 ? 1 : values.WarpScale);
        var f0 = 11.68 + 4.0 * Math.Cos(warpTime * 1.413 + 10);
        var f1 = 8.77 + 3.0 * Math.Cos(warpTime * 1.113 + 7);
        var f2 = 10.54 + 3.0 * Math.Cos(warpTime * 1.233 + 3);
        var f3 = 11.49 + 4.0 * Math.Cos(warpTime * 0.933 + 5);
        var invAspectX = 1 / AspectX;
        var invAspectY = 1 / AspectY;

        var start = new VertexMotion
        {
            Zoom = values.Zoom, ZoomExp = values.ZoomExp, Rot = values.Rot, Warp = values.Warp,
            Cx = values.Cx, Cy = values.Cy, Dx = values.Dx, Dy = values.Dy, Sx = values.Sx, Sy = values.Sy,
        };

        for (var n = 0; n < X.Length; n++)
        {
            double vx = X[n], vy = Y[n];
            var m = start;
            if (motion is not null)
                motion.Move(ref m, new VertexPoint(vx * 0.5 * AspectX + 0.5, vy * -0.5 * AspectY + 0.5, Rad[n], Ang[n]));

            // Scaled from a 60 Hz frame to this one.
            var zoom2 = Math.Pow(Math.Max(m.Zoom, 1e-6), Math.Pow(m.ZoomExp, Rad[n] * 2 - 1) * frames);
            var sx = Math.Pow(Math.Max(m.Sx, 1e-6), frames);
            var sy = Math.Pow(Math.Max(m.Sy, 1e-6), frames);
            var warp = m.Warp * frames;
            var rot = m.Rot * frames;

            // Initial coordinates, with the zoom.
            var zoom2Inv = 1 / zoom2;
            var u = vx * AspectX * 0.5 * zoom2Inv + 0.5;
            var v = -vy * AspectY * 0.5 * zoom2Inv + 0.5;

            // Stretch.
            u = (u - m.Cx) / sx + m.Cx;
            v = (v - m.Cy) / sy + m.Cy;

            // Wobble.
            u += warp * 0.0035 * Math.Sin(warpTime * 0.333 + warpScaleInv * (vx * f0 - vy * f3));
            v += warp * 0.0035 * Math.Cos(warpTime * 0.375 - warpScaleInv * (vx * f2 + vy * f1));
            u += warp * 0.0035 * Math.Cos(warpTime * 0.753 - warpScaleInv * (vx * f1 - vy * f2));
            v += warp * 0.0035 * Math.Sin(warpTime * 0.825 + warpScaleInv * (vx * f0 + vy * f3));

            // Rotation.
            var u2 = u - m.Cx;
            var v2 = v - m.Cy;
            var cos = Math.Cos(rot);
            var sin = Math.Sin(rot);
            u = u2 * cos - v2 * sin + m.Cx;
            v = u2 * sin + v2 * cos + m.Cy;

            // Drift.
            u -= m.Dx * frames;
            v -= m.Dy * frames;

            // The aspect undone.
            u = (u - 0.5) * invAspectX + 0.5;
            v = (v - 0.5) * invAspectY + 0.5;

            if (blendWeight < 0)
            {
                us[n] = (float)u;
                vs[n] = (float)v;
            }
            else
            {
                us[n] = (float)(us[n] * blendWeight + u * (1 - blendWeight));
                vs[n] = (float)(vs[n] * blendWeight + v * (1 - blendWeight));
            }
        }
    }

    /// <summary>The grid's triangles, two per cell, as indices into the points.</summary>
    public int[] Triangles()
    {
        var indices = new int[Columns * Rows * 6];
        var k = 0;
        for (var y = 0; y < Rows; y++)
            for (var x = 0; x < Columns; x++)
            {
                var a = y * (Columns + 1) + x;
                var b = a + 1;
                var c = a + Columns + 1;
                var d = c + 1;
                indices[k++] = a; indices[k++] = c; indices[k++] = b;
                indices[k++] = b; indices[k++] = c; indices[k++] = d;
            }
        return indices;
    }

    /// <summary>A zoom or stretch made for one 60 Hz frame, over <paramref name="seconds"/> instead.</summary>
    public static double PerFrame(double factor, double seconds) => Math.Pow(factor, seconds * PresetFps);
}
